// Annoter les rendus : on ouvre une vidéo ou une image, on dessine dessus,
// chaque note est écrite aussitôt sur le disque avec l'image concernée.
// Le serveur n'écoute que sur cette machine et ne contacte aucun site.
package main

import (
	"crypto/sha1"
	_ "embed"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"maps"
	"math"
	"net"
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
)

const version = "1.5"

// Si le premier port est pris par un autre logiciel, on passe au suivant.
var ports = []string{"127.0.0.1:47813", "127.0.0.1:38471", "127.0.0.1:28417"}
var addr string

//go:embed ui/index.html
var page []byte

type mark struct {
	T   string       `json:"t"` // trace, point, fleche
	Pts [][2]float64 `json:"pts"`
}

type note struct {
	N     int     `json:"n"`
	Frame int     `json:"frame"` // 0 = première image
	End   *int    `json:"end"`
	Time  float64 `json:"time"`
	EndT  float64 `json:"endTime"`
	Marks []mark  `json:"marks"`
	Text  string  `json:"text"`
	Cut   *cut    `json:"cut,omitempty"`
}

type cut struct { // raccord : le plan 1 ; le plan 2 est l'image de la note
	File  string   `json:"file,omitempty"` // si le plan 1 vient d'un autre rendu
	Frame int      `json:"frame"`
	Time  float64  `json:"time"`
	W     int      `json:"w"`
	H     int      `json:"h"`
	Marks []mark   `json:"marks"`
	Kinds []string `json:"kinds"` // ce qui cloche
}

type grade struct { // le rendu entier
	Stars map[string]int `json:"stars,omitempty"` // critère -> 1 à 5
	Score *int           `json:"score,omitempty"` // sur 10, versions 1.1 et 1.2
	Style string         `json:"style"`
	Why   string         `json:"why"`
}

// Les mêmes critères, dans le même ordre, sont dans ui/index.html.
var criteria = [][2]string{{"lumiere", "Lumière"}, {"qualite", "Qualité du rendu"}, {"scene", "Mise en scène"},
	{"jeu", "Jeu d'acteur"}, {"coherence", "Cohérence"}, {"physique", "Physique"}}

// overall écrit la note du rendu entier : moyenne des critères notés, vide si aucun ne l'est.
func (g *grade) overall() (s string, n int) {
	sum := 0
	for _, c := range criteria {
		if v := g.Stars[c[0]]; v >= 1 && v <= 5 {
			sum += v
			n++
		}
	}
	comma := func(x float64) string { // même arrondi que dans la page
		return strings.Replace(strconv.FormatFloat(math.Round(x*10)/10, 'f', -1, 64), ".", ",", 1)
	}
	if n > 0 {
		mean := float64(sum) / float64(n)
		word := " étoiles"
		if mean < 2 {
			word = " étoile"
		}
		return comma(mean) + word + " sur 5 (" + comma(2*mean) + " sur 10)", n
	}
	if g.Score != nil {
		return fmt.Sprintf("%d sur 10", *g.Score), 0
	}
	return "", 0
}

type doc struct {
	File    string  `json:"file"`
	Size    int64   `json:"size"`
	Kind    string  `json:"kind"` // video, image
	W       int     `json:"w"`
	H       int     `json:"h"`
	FPS     float64 `json:"fps"`
	Frames  int     `json:"frames"`
	Length  float64 `json:"duration"`
	Next    int     `json:"next"`
	Notes   []note  `json:"notes"`
	Draft   *note   `json:"draft"`
	Grade   *grade  `json:"grade,omitempty"`
	Updated string  `json:"updated"`
}

type item struct {
	ID    string `json:"id"`
	Name  string `json:"name"`
	Dir   string `json:"dir"`
	Kind  string `json:"kind"`
	Size  int64  `json:"size"`
	Mod   int64  `json:"mod"`
	Notes int    `json:"notes"`
	Seen  bool   `json:"seen"`
	// Pour le ménage
	Reason string `json:"reason,omitempty"`
	Hold   bool   `json:"hold,omitempty"`
	path   string
}

var (
	mu       sync.Mutex
	media    = map[string]string{} // identifiant -> chemin
	folders  = map[string]string{} // identifiant -> dossier de notes
	windows  = map[string]chan string{}
	lastSeen = time.Now().Add(80 * time.Second)
	notesDir string
	home     string
)

var videoExt = map[string]bool{".mp4": true, ".mov": true, ".m4v": true, ".webm": true, ".mkv": true}
var imageExt = map[string]bool{".png": true, ".jpg": true, ".jpeg": true, ".webp": true}
var mimeOf = map[string]string{".mp4": "video/mp4", ".mov": "video/mp4", ".m4v": "video/mp4", ".webm": "video/webm",
	".mkv": "video/webm", ".png": "image/png", ".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".webp": "image/webp"}
var imgName = regexp.MustCompile(`^N(\d{2,5})_F\d{4,7}_(note|zoom|brut|raccord|avant|zoomavant)\.jpg$`)

func kindOf(p string) string {
	e := strings.ToLower(filepath.Ext(p))
	if videoExt[e] {
		return "video"
	}
	if imageExt[e] {
		return "image"
	}
	return ""
}

func hash(path string) string {
	h := sha1.Sum([]byte(strings.ToLower(path)))
	return hex.EncodeToString(h[:8])
}

func register(path string) string {
	id := hash(path)
	mu.Lock()
	media[id] = path
	mu.Unlock()
	return id
}

func setup() {
	home, _ = os.UserHomeDir()
	loadConf()
	if d := os.Getenv("ANNOTER_NOTES"); d != "" {
		notesDir = d
	} else if conf.Notes != "" && (isDir(conf.Notes) || isDir(filepath.Dir(conf.Notes))) { // sinon disque débranché : dossier de départ
		notesDir = conf.Notes
	} else if sd := filepath.Join(home, "Downloads", "Seedance"); isDir(sd) {
		notesDir = filepath.Join(sd, "NOTES_RENDUS")
	} else {
		exe, _ := os.Executable()
		notesDir = filepath.Join(filepath.Dir(exe), "NOTES_RENDUS")
	}
	if err := os.MkdirAll(notesDir, 0o755); err != nil {
		fatal("Impossible de créer le dossier des notes :\n" + notesDir + "\n\n" + err.Error())
	}
}

func isDir(p string) bool { st, err := os.Stat(p); return err == nil && st.IsDir() }

// walk parcourt les dossiers regardés, les plus proches d'abord : images, vidéos, et textes sans genre.
func walk(depth int, limit time.Duration) (out []item, cut bool) {
	type dir struct {
		p string
		d int
	}
	var queue []dir
	mu.Lock()
	roots, notes := places(), notesDir
	mu.Unlock()
	been := map[string]bool{}
	for _, p := range roots {
		queue = append(queue, dir{filepath.Clean(p), 0})
	}
	stop := time.Now().Add(limit)
	for len(queue) > 0 && time.Now().Before(stop) {
		cur := queue[0]
		queue = queue[1:]
		if k := strings.ToLower(cur.p); been[k] || strings.EqualFold(cur.p, notes) {
			continue
		} else {
			been[k] = true
		}
		entries, _ := os.ReadDir(cur.p)
		own := 0 // un ancien dossier de notes de l'app
		for _, e := range entries {
			if n := e.Name(); n == "notes.json" || n == "NOTES.md" || n == "images" {
				own++
			}
		}
		if own == 3 {
			continue
		}
		for _, e := range entries {
			n := e.Name()
			p := filepath.Join(cur.p, n)
			if e.IsDir() {
				if cur.d < depth && n != "node_modules" && !strings.HasPrefix(n, ".") && !strings.HasPrefix(n, "_to_delete") {
					queue = append(queue, dir{p, cur.d + 1})
				}
				continue
			}
			k := kindOf(p)
			if k == "" && !textExt[strings.ToLower(filepath.Ext(n))] {
				continue
			}
			if st, err := e.Info(); err == nil && st.Size() > 0 {
				out = append(out, item{Name: n, Dir: cur.p, Kind: k, Size: st.Size(), Mod: st.ModTime().Unix(), path: p})
			}
		}
	}
	return out, len(queue) > 0
}

// scan : les rendus de l'accueil, du plus récent au plus ancien, 5 s au plus.
func scan() (out []item, cut bool) {
	loaded := map[string]bool{} // vidéo chargée : sa copie remplace l'original dans la liste
	mu.Lock()
	notes := notesDir
	mu.Unlock()
	dirs, _ := os.ReadDir(notes)
	for _, e := range dirs {
		folder := filepath.Join(notes, e.Name())
		if d, err := loadDoc(folder); err == nil && filepath.Dir(d.File) == folder {
			loaded[fmt.Sprint(filepath.Base(d.File), d.Size)] = true
			if st, err := os.Stat(d.File); err == nil && st.Size() > 0 {
				out = append(out, item{Name: filepath.Base(d.File), Dir: folder, Kind: kindOf(d.File), Size: st.Size(), Mod: st.ModTime().Unix(), path: d.File})
			}
		}
	}
	all, cut := walk(7, 5*time.Second)
	for _, it := range all {
		if it.Kind != "" && !loaded[fmt.Sprint(it.Name, it.Size)] {
			out = append(out, it)
		}
	}
	sort.SliceStable(out, func(i, j int) bool { return out[i].Mod > out[j].Mod })
	return out, cut
}

// short : un chemin lisible, sans le début commun à tout.
func short(p string) string {
	if rel, err := filepath.Rel(home, p); err == nil && !strings.HasPrefix(rel, "..") {
		return rel
	}
	return p
}

func loadDoc(folder string) (*doc, error) {
	b, err := os.ReadFile(filepath.Join(folder, "notes.json"))
	if err != nil {
		return nil, err
	}
	d := &doc{}
	return d, json.Unmarshal(b, d)
}

func writeAtomic(path string, b []byte) error {
	tmp := path + ".tmp"
	if err := os.WriteFile(tmp, b, 0o644); err != nil {
		return err
	}
	var err error
	for i := 0; i < 5; i++ { // un antivirus peut tenir le fichier un instant
		if err = os.Rename(tmp, path); err == nil {
			return nil
		}
		time.Sleep(40 * time.Millisecond)
	}
	return err
}

// folderFor retrouve ou choisit le dossier de notes d'un fichier : un dossier par fichier (chemin et taille).
func folderFor(path string, size int64) (string, *doc, error) {
	base := strings.TrimRight(strings.TrimSuffix(filepath.Base(path), filepath.Ext(path)), ". ")
	if r := []rune(base); len(r) > 80 {
		base = strings.TrimRight(string(r[:80]), ". ")
	}
	if base == "" {
		base = "rendu"
	}
	for i := 1; ; i++ {
		f := filepath.Join(notesDir, base)
		if i > 1 {
			f += "_" + strconv.Itoa(i)
		}
		d, err := loadDoc(f)
		if errors.Is(err, os.ErrNotExist) {
			return f, &doc{File: path, Size: size, Kind: kindOf(path), Next: 1, Notes: []note{}}, nil
		}
		if err != nil {
			return "", nil, fmt.Errorf("notes illisibles dans %s : %w", f, err)
		}
		// Même contenu déplacé ailleurs : les notes suivent.
		if d.Size == size && filepath.Base(d.File) == filepath.Base(path) {
			if st, err := os.Stat(d.File); filepath.Dir(d.File) != f || err != nil || st.Size() != size {
				d.File = path
			}
			return f, d, nil
		}
	}
}

// near dit si Claude peut déjà lire ce fichier : il est dans le dossier qui contient celui des notes.
func near(path string) bool {
	return inside(filepath.Dir(notesDir), path)
}

// keep range une copie du rendu à côté de ses notes et l'inscrit aussitôt. L'original n'est pas touché.
func keep(src io.Reader, name string, size int64) (string, error) {
	tmp, err := os.CreateTemp(notesDir, "chargement-*.tmp")
	if err != nil {
		return "", err
	}
	defer os.Remove(tmp.Name())
	n, err := io.Copy(tmp, src)
	if e := tmp.Close(); err == nil {
		err = e
	}
	if err == nil && n != size {
		err = fmt.Errorf("copie incomplète, %d octets sur %d", n, size)
	}
	if err != nil {
		return "", err
	}
	mu.Lock()
	defer mu.Unlock()
	folder, d, err := folderFor(filepath.Join(notesDir, name), size)
	if err != nil {
		return "", err
	}
	if err := os.MkdirAll(folder, 0o755); err != nil {
		return "", err
	}
	d.File = filepath.Join(folder, name)
	if err := os.Rename(tmp.Name(), d.File); err != nil {
		return "", err
	}
	d.Updated = time.Now().Format("2006-01-02 15:04:05")
	_, err = store(folder, d)
	return d.File, err
}

func clock(t float64) string {
	ms := int64(t*1000 + 0.5)
	return fmt.Sprintf("%02d:%02d.%03d", ms/60000, ms/1000%60, ms%1000)
}

// marksText décrit les tracés d'une note, en pourcentages et en pixels.
func marksText(marks []mark, w, h, first int, plan string) string {
	var s strings.Builder
	for i, m := range marks {
		if len(m.Pts) == 0 {
			continue
		}
		px := func(p [2]float64) string {
			return fmt.Sprintf("x %.1f %%, y %.1f %% (pixel %d, %d)", p[0]*100, p[1]*100, int(p[0]*float64(w)), int(p[1]*float64(h)))
		}
		x0, y0, x1, y1 := 1.0, 1.0, 0.0, 0.0
		for _, p := range m.Pts {
			x0, y0, x1, y1 = min(x0, p[0]), min(y0, p[1]), max(x1, p[0]), max(y1, p[1])
		}
		switch m.T {
		case "point":
			fmt.Fprintf(&s, "- Repère %d, %spoint : %s\n", i+first, plan, px(m.Pts[0]))
		case "fleche":
			fmt.Fprintf(&s, "- Repère %d, %sflèche : de %s vers %s\n", i+first, plan, px(m.Pts[0]), px(m.Pts[len(m.Pts)-1]))
		default:
			fmt.Fprintf(&s, "- Repère %d, %szone tracée : x %.1f à %.1f %%, y %.1f à %.1f %% (pixels %d,%d à %d,%d)\n", i+first, plan,
				x0*100, x1*100, y0*100, y1*100, int(x0*float64(w)), int(y0*float64(h)), int(x1*float64(w)), int(y1*float64(h)))
		}
	}
	return s.String()
}

// where dit où se trouve un plan : son image et son instant, et son fichier s'il vient d'ailleurs.
func where(kind string, frame int, t float64, file string) string {
	s := []string{}
	if kind == "video" {
		s = append(s, fmt.Sprintf("image %d, %s", frame+1, clock(t)))
	}
	if file != "" {
		s = append(s, "fichier "+filepath.Base(file))
	}
	return strings.Join(s, ", ")
}

// body donne le texte d'une note, puis ses tracés.
func body(n note, d *doc) string {
	text := strings.TrimSpace(n.Text)
	c := n.Cut
	if c == nil {
		if text == "" {
			text = "(pas encore de texte)"
		}
		return "\n\n" + text + "\n\n" + marksText(n.Marks, d.W, d.H, 1, "")
	}
	kind1, here := d.Kind, ""
	if c.File != "" {
		kind1 = kindOf(c.File)
		here = d.File
	}
	s := fmt.Sprintf("\n\nRaccord entre le plan 1 (%s) et le plan 2 (%s).\n", where(kind1, c.Frame, c.Time, c.File), where(d.Kind, n.Frame, n.Time, here))
	if len(c.Kinds) > 0 {
		s += "Ce qui cloche, coché : " + strings.Join(strings.Fields(strings.Join(c.Kinds, ", ")), " ") + ".\n"
	}
	if text != "" {
		s += "\n" + text + "\n"
	}
	return s + "\n" + marksText(c.Marks, c.W, c.H, 1, "plan 1, ") + marksText(n.Marks, d.W, d.H, len(c.Marks)+1, "plan 2, ")
}

func markdown(folder string, d *doc) string {
	var s strings.Builder
	fmt.Fprintf(&s, "# Notes sur %s\n\n- Fichier : %s\n", filepath.Base(d.File), d.File)
	if d.W == 0 {
		s.WriteString("- Chargé, pas encore lu par l'app\n")
	} else if d.Kind == "video" {
		fmt.Fprintf(&s, "- %d x %d, %.3f images par seconde, %d images, %s\n", d.W, d.H, d.FPS, d.Frames, clock(d.Length))
		s.WriteString("- L'image 1 est la première du fichier (dans ffmpeg, n = numéro moins 1).\n")
	} else {
		fmt.Fprintf(&s, "- Image fixe, %d x %d\n", d.W, d.H)
	}
	fmt.Fprintf(&s, "- Positions depuis le coin haut gauche. Dernier changement : %s\n- Dossier : %s\n", d.Updated, folder)
	s.WriteString(gradeText(d))
	notes := append([]note{}, d.Notes...)
	sort.SliceStable(notes, func(i, j int) bool { return notes[i].Frame < notes[j].Frame })
	for _, n := range notes {
		fmt.Fprintf(&s, "\n## Note %d", n.N)
		if d.Kind == "video" {
			fmt.Fprintf(&s, " : image %d, %s", n.Frame+1, clock(n.Time))
			if n.End != nil {
				fmt.Fprintf(&s, ", jusqu'à l'image %d, %s", *n.End+1, clock(n.EndT))
			}
		}
		s.WriteString(body(n, d))
		pics := [][3]string{{"note", "Image annotée", ""}, {"zoom", "Détail net", ""}, {"brut", "Image sans tracé", ""}}
		if n.Cut != nil {
			pics = [][3]string{{"raccord", "Image annotée", ", les deux plans côte à côte, plan 1 à gauche"}, {"zoomavant", "Détail net", ", plan 1"}, {"zoom", "Détail net", ", plan 2"},
				{"avant", "Image sans tracé", ", plan 1"}, {"brut", "Image sans tracé", ", plan 2"}}
		}
		for _, k := range pics {
			f := n.Frame
			if strings.HasSuffix(k[0], "avant") {
				f = n.Cut.Frame
			}
			name := fmt.Sprintf("N%02d_F%04d_%s.jpg", n.N, f+1, k[0])
			if _, err := os.Stat(filepath.Join(folder, "images", name)); err == nil {
				fmt.Fprintf(&s, "- %s : images/%s%s\n", k[1], name, k[2])
			}
		}
		if n.Cut != nil && n.Cut.File != "" {
			fmt.Fprintf(&s, "- Fichier du plan 1 : %s\n", n.Cut.File)
		}
	}
	if hasDraft(d) {
		s.WriteString("\n## Brouillon pas encore ajouté")
		if d.Kind == "video" {
			fmt.Fprintf(&s, " : image %d, %s", d.Draft.Frame+1, clock(d.Draft.Time))
		}
		s.WriteString(body(*d.Draft, d))
	}
	return s.String()
}

func gradeText(d *doc) string {
	g := d.Grade
	if g == nil {
		return ""
	}
	score, n := g.overall()
	style, why := g.Style, strings.TrimSpace(g.Why)
	if score == "" && why == "" {
		return ""
	}
	if score == "" {
		score = "pas encore de note"
	}
	stars := ""
	if n > 0 {
		for _, c := range criteria {
			if v := g.Stars[c[0]]; v >= 1 && v <= 5 {
				stars += fmt.Sprintf("- %s : %d sur 5\n", c[1], v)
			} else {
				stars += fmt.Sprintf("- %s : n/a\n", c[1])
			}
		}
		stars += "- La note du rendu entier est la moyenne des critères notés, calculée par l'app.\n- n/a : pas noté, ne compte pas dans la moyenne. Ce n'est pas un défaut : ce plan ne permet pas toujours d'en juger.\n\n"
	}
	if style == "" {
		style = "pas dit"
	}
	if why == "" {
		why = "(raison pas dite)"
	}
	return fmt.Sprintf("\n## Le rendu entier : %s, style : %s\n\n%s%s\n", score, style, stars, why)
}

func hasDraft(d *doc) bool {
	n := d.Draft
	return n != nil && (strings.TrimSpace(n.Text) != "" || len(n.Marks) > 0 || n.Cut != nil && len(n.Cut.Marks)+len(n.Cut.Kinds) > 0)
}

func writeIndex() error {
	type row struct {
		upd, line string
	}
	var rows []row
	dirs, _ := os.ReadDir(notesDir)
	for _, e := range dirs {
		if !e.IsDir() {
			continue
		}
		if d, err := loadDoc(filepath.Join(notesDir, e.Name())); err == nil {
			draft := ""
			if hasDraft(d) {
				draft = " et un brouillon"
			}
			if d.Grade != nil {
				if s, _ := d.Grade.overall(); s != "" {
					draft += ", " + s
				}
			}
			rows = append(rows, row{d.Updated, fmt.Sprintf("- %s : %d note(s)%s, %s/NOTES.md, fichier %s", d.Updated, len(d.Notes), draft, e.Name(), d.File)})
		}
	}
	sort.Slice(rows, func(i, j int) bool { return rows[i].upd > rows[j].upd })
	s := "# Rendus annotés, le plus récent en premier\n\nPour Claude : lire le NOTES.md du premier dossier, puis ouvrir ses images.\n\n"
	for _, r := range rows {
		s += r.line + "\n"
	}
	return writeAtomic(filepath.Join(notesDir, "INDEX.md"), []byte(s))
}

func store(folder string, d *doc) (string, error) {
	if err := os.MkdirAll(filepath.Join(folder, "images"), 0o755); err != nil {
		return "", err
	}
	b, _ := json.MarshalIndent(d, "", " ")
	if err := writeAtomic(filepath.Join(folder, "notes.json"), b); err != nil {
		return "", err
	}
	// Les images d'une note supprimée partent avec elle.
	keep := map[int]bool{}
	for _, n := range d.Notes {
		keep[n.N] = true
	}
	if d.Draft != nil && d.Draft.Cut != nil { // le plan 1 d'un raccord en cours
		keep[d.Next] = true
	}
	files, _ := os.ReadDir(filepath.Join(folder, "images"))
	for _, f := range files {
		if m := imgName.FindStringSubmatch(f.Name()); m != nil {
			if n, _ := strconv.Atoi(m[1]); !keep[n] {
				os.Remove(filepath.Join(folder, "images", f.Name()))
			}
		}
	}
	md := markdown(folder, d)
	if err := writeAtomic(filepath.Join(folder, "NOTES.md"), []byte(md)); err != nil {
		return "", err
	}
	return md, writeIndex()
}

func reply(w http.ResponseWriter, v any) {
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	json.NewEncoder(w).Encode(v)
}

func fail(w http.ResponseWriter, code int, msg string) {
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.WriteHeader(code)
	json.NewEncoder(w).Encode(map[string]string{"error": msg})
}

func handleRecents(w http.ResponseWriter, r *http.Request) {
	all, cut := scan()
	counts := map[string]int{}
	dirs, _ := os.ReadDir(notesDir)
	for _, e := range dirs {
		if d, err := loadDoc(filepath.Join(notesDir, e.Name())); err == nil {
			counts[fmt.Sprint(filepath.Base(d.File), d.Size)] = len(d.Notes)
		}
	}
	out, total := map[string][]item{"video": {}, "image": {}}, map[string]int{}
	mu.Lock()
	seen := maps.Clone(conf.Seen)
	mu.Unlock()
	for _, it := range all {
		total[it.Kind]++
		n, _ := strconv.Atoi(r.URL.Query().Get(it.Kind))
		if len(out[it.Kind]) < max(n, 24) {
			it.ID = register(it.path)
			key := fmt.Sprint(it.Name, it.Size)
			n, open := counts[key]
			it.Notes, it.Seen, it.Dir = n, open || seen[key], short(it.Dir)
			out[it.Kind] = append(out[it.Kind], it)
		}
	}
	reply(w, map[string]any{"video": out["video"], "image": out["image"], "total": total, "cut": cut})
}

func handleOpen(w http.ResponseWriter, r *http.Request) {
	var q struct {
		ID, Path, Name, Win string
		Size                int64
		Dialog              bool
	}
	if json.NewDecoder(r.Body).Decode(&q) != nil {
		fail(w, 400, "Demande illisible.")
		return
	}
	path := q.Path
	switch {
	case q.Dialog:
		if path = pickFile(filepath.Join(home, "Downloads")); path == "" {
			reply(w, map[string]bool{"cancelled": true})
			return
		}
	case q.ID != "":
		mu.Lock()
		path = media[q.ID]
		mu.Unlock()
	case q.Name != "": // fichier glissé dans la fenêtre : le navigateur ne donne que son nom et sa taille
		if kindOf(q.Name) == "" {
			path = q.Name
			break
		}
		all, _ := scan()
		for _, it := range all {
			if it.Name == q.Name && it.Size == q.Size {
				path = it.path
				break
			}
		}
		if path == "" { // la page envoie alors le fichier lui-même
			fail(w, 404, "Fichier à charger.")
			return
		}
	}
	kind := kindOf(path)
	if kind == "" {
		fail(w, 415, "Ce type de fichier ne s'annote pas ici. Vidéos : mp4, mov, m4v, webm, mkv. Images : png, jpg, webp.")
		return
	}
	st, err := os.Stat(path)
	if err != nil || st.IsDir() {
		fail(w, 410, "Fichier introuvable : "+path)
		return
	}
	mu.Lock()
	folder, d, err := folderFor(path, st.Size())
	mu.Unlock()
	if err != nil {
		fail(w, 500, err.Error())
		return
	}
	warn, loaded := "", false
	if path = d.File; !near(path) {
		f, err := os.Open(path)
		if err == nil {
			var p string
			if p, err = keep(f, filepath.Base(path), st.Size()); err == nil {
				path, loaded = p, true
				mu.Lock()
				folder, d, err = folderFor(path, st.Size())
				mu.Unlock()
			}
			f.Close()
		}
		if err != nil { // disque plein, fichier tenu : on annote quand même l'original
			warn = "La copie n'a pas pu se faire : " + err.Error() + ". Tu annotes l'original, et Claude ne pourra peut-être pas l'ouvrir."
		}
	}
	id := register(path)
	mu.Lock()
	folders[id] = folder
	if key := fmt.Sprint(filepath.Base(path), st.Size()); !conf.Seen[key] {
		if conf.Seen == nil {
			conf.Seen = map[string]bool{}
		}
		conf.Seen[key] = true
		saveConf()
	}
	for win, c := range windows { // une seule fenêtre à la fois sur un même fichier
		if win != q.Win {
			select {
			case c <- id:
			default:
			}
		}
	}
	mu.Unlock()
	var info *videoInfo
	if kind == "video" {
		info, _ = readVideoInfo(path) // sinon la page mesure la cadence elle-même
	}
	reply(w, map[string]any{"id": id, "name": filepath.Base(path), "doc": d, "info": info, "folder": folder, "text": markdown(folder, d), "warn": warn, "loaded": loaded})
}

// handleLoad reçoit un fichier glissé dans la fenêtre depuis n'importe quel dossier ou disque.
func handleLoad(w http.ResponseWriter, r *http.Request) {
	name := r.URL.Query().Get("name")
	if kindOf(name) == "" || r.ContentLength <= 0 || strings.ContainsAny(name, `<>:"/\|?*`) || strings.ContainsFunc(name, func(c rune) bool { return c < 32 }) {
		fail(w, 400, "Ce fichier ne peut pas être chargé.")
		return
	}
	path, err := keep(r.Body, name, r.ContentLength)
	if err != nil {
		fail(w, 500, "La vidéo n'a pas pu être rangée : "+err.Error())
		return
	}
	reply(w, map[string]string{"path": path})
}

func handleSave(w http.ResponseWriter, r *http.Request) {
	id := r.URL.Query().Get("id")
	d := &doc{}
	if err := json.NewDecoder(io.LimitReader(r.Body, 64<<20)).Decode(d); err != nil {
		fail(w, 400, "Notes illisibles.")
		return
	}
	mu.Lock()
	defer mu.Unlock()
	folder, path := folders[id], media[id]
	if folder == "" {
		fail(w, 404, "Rendu inconnu, rouvre-le.")
		return
	}
	d.File = path
	d.Updated = time.Now().Format("2006-01-02 15:04:05")
	md, err := store(folder, d)
	if err != nil {
		fail(w, 500, err.Error())
		return
	}
	reply(w, map[string]string{"text": md})
}

func handleImage(w http.ResponseWriter, r *http.Request) {
	name := r.URL.Query().Get("name")
	if !imgName.MatchString(name) {
		fail(w, 400, "Nom d'image refusé.")
		return
	}
	b, err := io.ReadAll(io.LimitReader(r.Body, 128<<20))
	if err != nil || len(b) < 4 || b[0] != 0xFF || b[1] != 0xD8 {
		fail(w, 400, "Image illisible.")
		return
	}
	mu.Lock()
	defer mu.Unlock()
	folder := folders[r.URL.Query().Get("id")]
	if folder == "" {
		fail(w, 404, "Rendu inconnu, rouvre-le.")
		return
	}
	d, err := loadDoc(folder)
	if err == nil {
		err = writeAtomic(filepath.Join(folder, "images", name), b)
	}
	if err == nil {
		err = writeAtomic(filepath.Join(folder, "NOTES.md"), []byte(markdown(folder, d)))
	}
	if err != nil {
		fail(w, 500, err.Error())
		return
	}
	reply(w, map[string]string{"text": markdown(folder, d)})
}

// handleLive reste ouvert tant que la fenêtre vit : c'est lui qui dit quand fermer le programme.
func handleLive(w http.ResponseWriter, r *http.Request) {
	win := r.URL.Query().Get("win")
	c := make(chan string, 4)
	mu.Lock()
	windows[win] = c
	mu.Unlock()
	defer func() {
		mu.Lock()
		if windows[win] == c {
			delete(windows, win)
		}
		lastSeen = time.Now()
		mu.Unlock()
	}()
	w.Header().Set("Content-Type", "text/event-stream")
	fmt.Fprint(w, ": ok\n\n")
	w.(http.Flusher).Flush()
	for {
		select {
		case id := <-c:
			fmt.Fprintf(w, "data: %s\n\n", id)
		case <-time.After(20 * time.Second):
			fmt.Fprint(w, ": ok\n\n")
		case <-r.Context().Done():
			return
		}
		w.(http.Flusher).Flush()
	}
}

// guard refuse toute page qui ne serait pas celle de l'app.
func guard(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		site := r.Header.Get("Sec-Fetch-Site")
		origin := r.Header.Get("Origin")
		if r.Host != addr || (origin != "" && origin != "http://"+addr) || site == "cross-site" || site == "same-site" {
			http.Error(w, "refusé", 403)
			return
		}
		w.Header().Set("Cache-Control", "no-store")
		w.Header().Set("Content-Security-Policy", "default-src 'self' 'unsafe-inline' data: blob:; frame-ancestors 'none'")
		next.ServeHTTP(w, r)
	})
}

// listen prend le premier port libre. Si l'app tourne déjà, elle ouvre une fenêtre de plus et s'arrête là.
func listen(query string) net.Listener {
	var last error
	for _, a := range ports {
		ln, err := net.Listen("tcp", a)
		if err == nil {
			addr = a
			return ln
		}
		last = err
		c := http.Client{Timeout: 2 * time.Second}
		r, err := c.Get("http://" + a + "/api/ping")
		if err != nil {
			continue
		}
		b, _ := io.ReadAll(io.LimitReader(r.Body, 100))
		r.Body.Close()
		if string(b) == "annoter "+version {
			if err := openWindow("http://" + a + "/" + query); err != nil {
				fatal("Impossible d'ouvrir la fenêtre : " + err.Error())
			}
			os.Exit(0)
		}
		if strings.HasPrefix(string(b), "annoter ") {
			fatal("Une autre version de l'app est encore ouverte.\n\nFerme sa fenêtre, attends dix secondes, puis relance.")
		}
	}
	fatal("L'app ne peut pas démarrer, ses trois ports sont pris.\n\n" + last.Error())
	return nil
}

func main() {
	setup()
	query := ""
	if len(os.Args) > 1 { // fichier glissé sur l'icône, ou « Ouvrir avec »
		if p, err := filepath.Abs(os.Args[1]); err == nil {
			query = "?ouvrir=" + url.QueryEscape(p)
		}
	}
	ln := listen(query)
	start := "http://" + addr + "/" + query
	mux := http.NewServeMux()
	mux.HandleFunc("GET /{$}", func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Content-Type", "text/html; charset=utf-8")
		w.Write(page)
	})
	mux.HandleFunc("GET /api/ping", func(w http.ResponseWriter, r *http.Request) { fmt.Fprint(w, "annoter "+version) })
	mux.HandleFunc("GET /api/live", handleLive)
	mux.HandleFunc("GET /api/recents", handleRecents)
	mux.HandleFunc("POST /api/open", handleOpen)
	mux.HandleFunc("POST /api/load", handleLoad)
	mux.HandleFunc("POST /api/save", handleSave)
	mux.HandleFunc("POST /api/image", handleImage)
	mux.HandleFunc("/api/settings", handleSettings)
	mux.HandleFunc("POST /api/folder", handleFolder)
	mux.HandleFunc("GET /api/menage", handleMenage)
	mux.HandleFunc("GET /api/menage/dossier", handleGroup)
	mux.HandleFunc("GET /api/usage", handleUse)
	mux.HandleFunc("POST /api/throw", handleThrow)
	mux.HandleFunc("POST /api/bin", func(w http.ResponseWriter, r *http.Request) { openBin(); reply(w, true) })
	mux.HandleFunc("POST /api/reveal", func(w http.ResponseWriter, r *http.Request) {
		mu.Lock()
		dir := folders[r.URL.Query().Get("id")]
		mu.Unlock()
		if !isDir(dir) {
			dir = notesDir
		}
		reveal(dir)
		reply(w, true)
	})
	mux.HandleFunc("GET /image/{id}/{name}", func(w http.ResponseWriter, r *http.Request) {
		mu.Lock()
		dir := folders[r.PathValue("id")]
		mu.Unlock()
		name := r.PathValue("name")
		if dir == "" || !imgName.MatchString(name) {
			http.NotFound(w, r)
			return
		}
		http.ServeFile(w, r, filepath.Join(dir, "images", name))
	})
	mux.HandleFunc("GET /media/{id}", func(w http.ResponseWriter, r *http.Request) {
		mu.Lock()
		p := media[r.PathValue("id")]
		mu.Unlock()
		if p == "" {
			http.NotFound(w, r)
			return
		}
		w.Header().Set("Content-Type", mimeOf[strings.ToLower(filepath.Ext(p))])
		http.ServeFile(w, r, p)
	})
	go func() {
		for range time.Tick(2 * time.Second) {
			mu.Lock()
			done := len(windows) == 0 && time.Since(lastSeen) > 8*time.Second
			mu.Unlock()
			if done {
				os.Exit(0)
			}
		}
	}()
	go func() {
		if err := openWindow(start); err != nil {
			fatal("Impossible d'ouvrir la fenêtre : " + err.Error())
		}
	}()
	fatal(http.Serve(ln, guard(mux)).Error())
}
