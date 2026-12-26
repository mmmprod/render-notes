package main

import (
	"bytes"
	"compress/gzip"
	"encoding/json"
	"fmt"
	"html"
	"io"
	"net/http"
	"net/url"
	"os"
	"path/filepath"
	"regexp"
	"sort"
	"strconv"
	"strings"
	"sync"
	"time"

	"github.com/klauspost/compress/zstd"
)

// Le ménage : à quoi sert chaque image, lu dans les pages, textes, scripts, projets Blender et Premiere des mêmes dossiers.

type ref struct{ name, parent string } // image citée : son nom, et son dossier quand le texte le dit

type reading struct {
	size, mod int64
	refs      []ref
	bad       bool // pas lu
}

type use struct {
	parent, dir, file string // dir : dossier du texte qui cite
	strong            bool   // page de travail ou projet : l'image y sert vraiment
}

var (
	reads    = map[string]*reading{} // texte -> ce qu'il cite
	reading1 sync.Mutex              // un seul ménage à la fois
	groups   = map[string][]item{}   // dossier d'images -> ses images
)

var textExt = map[string]bool{".html": true, ".htm": true, ".json": true, ".md": true, ".txt": true, ".csv": true, ".py": true, ".xml": true,
	".fcpxml": true, ".prproj": true, ".blend": true}
var mediaExt = [][]byte{[]byte("png"), []byte("jpg"), []byte("jpeg"), []byte("webp"), []byte("mp4"), []byte("mov"), []byte("m4v"), []byte("webm"), []byte("mkv")}
var uniEsc = regexp.MustCompile(`\\u[0-9a-fA-F]{4}`)

const back = 500 // longueur de chemin lue avant l'extension

const soft = " '(),;=[]{}:" // ce qui peut précéder un nom dans une phrase

func hardStop(c byte) bool { return c < 32 || strings.IndexByte("\"<>|*?`", c) >= 0 }

// refsIn relève les noms d'images et de vidéos cités dans un texte, aussi gros soit-il.
func refsIn(r io.Reader) ([]ref, error) {
	seen := map[ref]bool{}
	buf := make([]byte, 0, 4<<20)
	from := 0
	for {
		n, err := io.ReadFull(r, buf[len(buf):cap(buf)])
		buf = buf[:len(buf)+n]
		last := err != nil
		limit := len(buf)
		if !last {
			limit -= 8
		}
		for i := from; i < limit; {
			j := bytes.IndexByte(buf[i:limit], '.')
			if j < 0 {
				break
			}
			i += j + 1
			for _, e := range mediaExt {
				if len(buf)-i >= len(e) && bytes.EqualFold(buf[i:i+len(e)], e) {
					a := i - 1
					for a > 0 && i-a < back && !hardStop(buf[a-1]) {
						a--
					}
					addRefs(seen, string(buf[a:i+len(e)]))
					break
				}
			}
		}
		if last {
			if err != io.EOF && err != io.ErrUnexpectedEOF {
				return nil, err
			}
			break
		}
		keep := copy(buf, buf[limit-back-8:])
		buf, from = buf[:keep], back+8
	}
	out := make([]ref, 0, len(seen))
	for k := range seen {
		out = append(out, k)
	}
	return out, nil
}

func addRefs(seen map[ref]bool, s string) {
	s = uniEsc.ReplaceAllStringFunc(s, func(m string) string {
		n, _ := strconv.ParseUint(m[2:], 16, 32)
		return string(rune(n))
	})
	if strings.Contains(s, "%") {
		if u, err := url.PathUnescape(s); err == nil {
			s = u
		}
	}
	if strings.Contains(s, "&") {
		s = html.UnescapeString(s)
	}
	p := strings.Split(strings.ToLower(strings.ReplaceAll(s, `\`, "/")), "/")
	name := strings.TrimSpace(p[len(p)-1])
	parent := ""
	for i := len(p) - 2; i >= 0 && parent == ""; i-- { // les barres doublées du JSON laissent des vides
		parent = strings.TrimSpace(p[i])
	}
	if parent == "." || parent == ".." {
		parent = ""
	}
	seen[ref{name, parent}] = true
	// « voir l'image a.png » : le nom commence peut-être après un espace ou une ponctuation.
	for n := 0; n < 14; n++ {
		i := strings.IndexAny(name, soft)
		if i < 0 {
			return
		}
		name = strings.TrimSpace(name[i+1:])
		seen[ref{name, ""}] = true
	}
}

func readRefs(path string) ([]ref, error) {
	f, err := os.Open(path)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	var r io.Reader = f
	head := make([]byte, 4)
	n, _ := io.ReadFull(f, head)
	f.Seek(0, io.SeekStart)
	switch {
	case n == 4 && bytes.Equal(head, []byte{0x28, 0xb5, 0x2f, 0xfd}): // Blender compressé
		z, err := zstd.NewReader(f, zstd.WithDecoderConcurrency(1))
		if err != nil {
			return nil, err
		}
		defer z.Close()
		r = z
	case n >= 2 && head[0] == 0x1f && head[1] == 0x8b: // Premiere, anciens Blender
		z, err := gzip.NewReader(f)
		if err != nil {
			return nil, err
		}
		defer z.Close()
		r = z
	}
	return refsIn(r)
}

// strongFile : copilote, projet Blender ou montage. Une image qui y figure sert.
func strongFile(path string) bool {
	b := strings.ToUpper(filepath.Base(path))
	e := strings.ToLower(filepath.Ext(b))
	return strings.HasPrefix(b, "COPILOTE") || e == ".blend" || e == ".prproj" || e == ".fcpxml"
}

// usage lit tous les textes (ceux qui ont changé seulement, ensuite) et rend l'index des noms cités.
func usage(texts []item) (map[string][]use, []string) {
	work := make(chan item)
	var wg sync.WaitGroup
	var m sync.Mutex
	for i := 0; i < 6; i++ {
		wg.Add(1)
		go func() {
			defer wg.Done()
			for t := range work {
				refs, err := readRefs(t.path)
				m.Lock()
				reads[t.path] = &reading{t.Size, t.Mod, refs, err != nil}
				m.Unlock()
			}
		}()
	}
	for _, t := range texts {
		m.Lock()
		old := reads[t.path]
		m.Unlock()
		if old == nil || old.bad || old.size != t.Size || old.mod != t.Mod {
			work <- t
		}
	}
	close(work)
	wg.Wait()
	index, bad := map[string][]use{}, []string{}
	for _, t := range texts {
		r := reads[t.path]
		if r.bad {
			bad = append(bad, t.path)
		}
		u := use{dir: strings.ToLower(t.Dir), file: t.path, strong: strongFile(t.path)}
		for _, x := range r.refs {
			u.parent = x.parent
			index[x.name] = append(index[x.name], u)
		}
	}
	return index, bad
}

// endsWith : le texte finit par ce nom de dossier, seul ou après une ponctuation.
func endsWith(s, name string) bool {
	rest, ok := strings.CutSuffix(s, name)
	return ok && (rest == "" || strings.IndexByte(soft, rest[len(rest)-1]) >= 0)
}

// usedBy dit où une image est citée : d'abord là où elle sert vraiment.
func usedBy(index map[string][]use, path string) (strong, weak string) {
	dir := strings.ToLower(filepath.Dir(path))
	for _, u := range index[strings.ToLower(filepath.Base(path))] {
		if u.parent != "" && !endsWith(u.parent, filepath.Base(dir)) || u.parent == "" && dir != u.dir && !strings.HasPrefix(dir, strings.TrimSuffix(u.dir, string(filepath.Separator))+string(filepath.Separator)) {
			continue
		}
		if u.strong && strong == "" {
			strong = u.file
		} else if !u.strong && weak == "" {
			weak = u.file
		}
	}
	return
}

// noted : les fichiers qui portent des notes, par nom et taille.
func noted() map[string]int {
	counts := map[string]int{}
	dirs, _ := os.ReadDir(notesDir)
	for _, e := range dirs {
		if d, err := loadDoc(filepath.Join(notesDir, e.Name())); err == nil {
			n := len(d.Notes)
			if hasDraft(d) || d.Grade != nil {
				n = max(n, 1)
			}
			counts[fmt.Sprint(filepath.Base(d.File), d.Size)] = n
		}
	}
	return counts
}

// why dit pourquoi garder une image ; hold : elle ne part pas avec un dossier entier.
func why(index map[string][]use, notes map[string]int, it item) (reason string, hold bool) {
	if notes[fmt.Sprint(it.Name, it.Size)] > 0 {
		return "a tes notes", true
	}
	strong, weak := usedBy(index, it.path)
	if strong != "" {
		return "sert dans " + filepath.Base(strong), true
	}
	if weak != "" {
		return "citée dans " + filepath.Base(weak), false
	}
	return "", false
}

type group struct {
	ID     string   `json:"id"`
	Dir    string   `json:"dir"`
	N      int      `json:"n"`
	Size   int64    `json:"size"`
	Mod    int64    `json:"mod"`
	Held   int      `json:"held"`   // gardées d'office
	Reason string   `json:"reason"` // pourquoi regarder avant
	Safe   bool     `json:"safe"`
	Seen   []string `json:"seen"` // trois vignettes
}

func handleMenage(w http.ResponseWriter, r *http.Request) {
	reading1.Lock()
	defer reading1.Unlock()
	files, cut := walk(12, 90*time.Second)
	var texts []item
	byDir := map[string][]item{}
	for _, it := range files {
		if it.Kind == "image" {
			byDir[it.Dir] = append(byDir[it.Dir], it)
		} else if it.Kind == "" {
			texts = append(texts, it)
		}
	}
	index, bad := usage(texts)
	notes := noted()
	old := time.Now().Add(-14 * 24 * time.Hour).Unix()
	out, all := []group{}, map[string][]item{}
	for dir, l := range byDir {
		sort.Slice(l, func(i, j int) bool { return l[i].Name < l[j].Name })
		g := group{ID: hash(dir), Dir: short(dir), N: len(l)}
		weak, strong := "", ""
		for i := range l {
			it := &l[i]
			it.ID = register(it.path)
			it.Reason, it.Hold = why(index, notes, *it)
			g.Size += it.Size
			g.Mod = max(g.Mod, it.Mod)
			if it.Hold {
				g.Held++
				strong = it.Reason
			} else if it.Reason != "" {
				weak = it.Reason
			}
		}
		if st, err := os.Stat(dir); err == nil {
			g.Mod = max(g.Mod, st.ModTime().Unix())
		}
		switch {
		case g.Held == 1:
			g.Reason = "Une image " + strong + " : gardée"
		case g.Held > 1:
			g.Reason = fmt.Sprintf("%d images gardées : la dernière %s", g.Held, strong)
		case weak != "":
			g.Reason = "Au moins une image " + weak
		case g.Mod > old:
			g.Reason = "Dossier touché il y a moins de 14 jours"
		case g.N < 20:
			g.Reason = "Citées nulle part"
		case cut:
			g.Reason = "Tous tes dossiers n'ont pas pu être lus"
		default:
			g.Safe = true
		}
		g.Seen = []string{l[0].ID}
		if g.N > 1 {
			g.Seen = append(g.Seen, l[g.N/2].ID)
		}
		if g.N > 2 {
			g.Seen = append(g.Seen, l[g.N-1].ID)
		}
		all[g.ID] = l
		out = append(out, g)
	}
	sort.Slice(out, func(i, j int) bool { return out[i].Size > out[j].Size })
	mu.Lock()
	groups = all
	mu.Unlock()
	for i := range bad {
		bad[i] = short(bad[i])
	}
	reply(w, map[string]any{"groups": out, "cut": cut, "texts": len(texts), "bad": bad})
}

func handleGroup(w http.ResponseWriter, r *http.Request) {
	mu.Lock()
	l := groups[r.URL.Query().Get("id")]
	mu.Unlock()
	reply(w, l)
}

// handleUse : avant de jeter un seul fichier depuis la liste.
func handleUse(w http.ResponseWriter, r *http.Request) {
	mu.Lock()
	path := media[r.URL.Query().Get("id")]
	mu.Unlock()
	st, err := os.Stat(path)
	if err != nil {
		fail(w, 404, "Fichier introuvable.")
		return
	}
	reading1.Lock()
	defer reading1.Unlock()
	files, cut := walk(12, 90*time.Second)
	var texts []item
	for _, it := range files {
		if it.Kind == "" {
			texts = append(texts, it)
		}
	}
	index, bad := usage(texts)
	reasons := []string{}
	if n := noted()[fmt.Sprint(filepath.Base(path), st.Size())]; n > 0 {
		reasons = append(reasons, "a tes notes")
	}
	twins := 0
	for _, p := range copies(path, st.Size(), files) { // la copie de l'app et l'original comptent ensemble
		twins++
		strong, weak := usedBy(index, p)
		for _, f := range []string{strong, weak} {
			if f != "" && len(reasons) < 4 {
				reasons = append(reasons, "sert dans "+short(f))
			}
		}
	}
	reply(w, map[string]any{"reasons": reasons, "copies": twins, "partial": cut || len(bad) > 0})
}

// copies : le fichier, et son original quand l'app en a rangé une copie avec les notes.
func copies(path string, size int64, files []item) []string {
	out := []string{path}
	if rel, err := filepath.Rel(notesDir, path); err != nil || strings.HasPrefix(rel, "..") {
		return out
	}
	for _, it := range files {
		if it.path != path && it.Size == size && it.Name == filepath.Base(path) {
			out = append(out, it.path)
		}
	}
	return out
}

// handleThrow met à la Corbeille de Windows. Jamais d'effacement définitif.
func handleThrow(w http.ResponseWriter, r *http.Request) {
	var q struct {
		IDs   []string
		Group string
		Twins bool
	}
	if json.NewDecoder(r.Body).Decode(&q) != nil {
		fail(w, 400, "Demande illisible.")
		return
	}
	var paths []string
	mu.Lock()
	for _, id := range q.IDs {
		if p := media[id]; p != "" {
			paths = append(paths, p)
		}
	}
	for _, it := range groups[q.Group] {
		if !it.Hold {
			paths = append(paths, it.path)
		}
	}
	mu.Unlock()
	if q.Twins && len(paths) == 1 {
		if st, err := os.Stat(paths[0]); err == nil {
			files, _ := walk(12, 90*time.Second)
			paths = copies(paths[0], st.Size(), files)
		}
	}
	there := paths[:0]
	for _, p := range paths {
		if st, err := os.Stat(p); err == nil && !st.IsDir() && kindOf(p) != "" {
			there = append(there, p)
		}
	}
	if len(there) == 0 {
		fail(w, 404, "Rien à jeter : ces fichiers ne sont plus là.")
		return
	}
	err := recycle(there)
	gone, freed := 0, map[string]bool{}
	for _, p := range there {
		if _, e := os.Stat(p); os.IsNotExist(e) {
			gone++
			freed[hash(p)] = true
		}
	}
	mu.Lock()
	for g, l := range groups {
		rest := l[:0:0]
		for _, it := range l {
			if !freed[it.ID] {
				rest = append(rest, it)
			}
		}
		groups[g] = rest
	}
	mu.Unlock()
	msg := ""
	if err != nil {
		msg = err.Error()
	} else if gone < len(there) {
		msg = "Windows a laissé en place les autres : ils sont peut-être ouverts dans un autre programme."
	}
	reply(w, map[string]any{"gone": gone, "asked": len(there), "error": msg})
}
