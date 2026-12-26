package main

import (
	"encoding/json"
	"errors"
	"fmt"
	"net/http"
	"os"
	"path/filepath"
	"strings"
)

// Les réglages de l'app, gardés sur ce PC à côté du profil de la fenêtre.
type settings struct {
	Notes  string          `json:"notes,omitempty"`  // dossier des notes, si choisi
	Places []string        `json:"places,omitempty"` // dossiers regardés, si choisis
	Folded map[string]bool `json:"folded,omitempty"` // listes repliées
	Seen   map[string]bool `json:"seen,omitempty"`   // rendus déjà ouverts, nom et taille
}

var conf settings

func confPath() string {
	d, err := os.UserCacheDir()
	if err != nil {
		d = home
	}
	return filepath.Join(d, "AnnoterRendus", "reglages.json")
}

func loadConf() {
	if b, err := os.ReadFile(confPath()); err == nil {
		json.Unmarshal(b, &conf)
	}
}

func saveConf() error { // mu tenu
	os.MkdirAll(filepath.Dir(confPath()), 0o755)
	b, _ := json.MarshalIndent(conf, "", " ")
	return writeAtomic(confPath(), b)
}

// places : les dossiers regardés, ceux de départ tant que rien n'est choisi.
func places() []string {
	if len(conf.Places) > 0 {
		return conf.Places
	}
	l := []string{filepath.Join(home, "Downloads"), filepath.Join(home, "Videos"), filepath.Join(home, "Desktop")}
	if od := os.Getenv("OneDrive"); od != "" && od != home { // Windows y déplace souvent le Bureau
		l = append(l, filepath.Join(od, "Desktop"))
	}
	out := []string{}
	for _, p := range l {
		if isDir(p) {
			out = append(out, p)
		}
	}
	return out
}

func inside(dir, p string) bool {
	rel, err := filepath.Rel(dir, p)
	return err == nil && !filepath.IsAbs(rel) && rel != ".." && !strings.HasPrefix(rel, ".."+string(filepath.Separator))
}

func handleSettings(w http.ResponseWriter, r *http.Request) {
	warn := ""
	if r.Method == "POST" {
		var q struct {
			Notes  *string
			Places *[]string
			Folded map[string]bool
		}
		if json.NewDecoder(r.Body).Decode(&q) != nil {
			fail(w, 400, "Demande illisible.")
			return
		}
		mu.Lock()
		defer mu.Unlock()
		if q.Notes != nil {
			var err error
			if warn, err = moveNotes(*q.Notes); err != nil {
				fail(w, 409, err.Error())
				return
			}
		}
		if q.Places != nil {
			for _, p := range *q.Places {
				if !isDir(p) {
					fail(w, 409, "Dossier introuvable : "+p)
					return
				}
			}
			conf.Places = *q.Places
		}
		for k, v := range q.Folded {
			if conf.Folded == nil {
				conf.Folded = map[string]bool{}
			}
			conf.Folded[k] = v
		}
		if err := saveConf(); err != nil {
			fail(w, 500, "Réglage non enregistré : "+err.Error())
			return
		}
	} else {
		mu.Lock()
		defer mu.Unlock()
	}
	folded := conf.Folded
	if folded == nil {
		folded = map[string]bool{}
	}
	reply(w, map[string]any{"notes": notesDir, "places": places(), "chosen": len(conf.Places) > 0, "folded": folded, "warn": warn})
}

func handleFolder(w http.ResponseWriter, r *http.Request) {
	reply(w, map[string]string{"path": pickFolder()})
}

// moveNotes change le dossier des notes et y emmène celles qui existent.
func moveNotes(to string) (string, error) {
	if !isDir(to) {
		return "", errors.New("Dossier introuvable : " + to)
	}
	if !strings.EqualFold(filepath.Base(to), "NOTES_RENDUS") {
		to = filepath.Join(to, "NOTES_RENDUS")
	}
	from := notesDir
	if strings.EqualFold(filepath.Clean(to), filepath.Clean(from)) {
		return "", nil
	}
	if inside(from, to) {
		return "", errors.New("Choisis un dossier en dehors de celui des notes actuelles.")
	}
	if err := os.MkdirAll(to, 0o755); err != nil {
		return "", fmt.Errorf("Impossible d'écrire dans ce dossier : %w", err)
	}
	type move struct{ a, b string }
	var done []move
	left := false
	dirs, _ := os.ReadDir(from)
	for _, e := range dirs {
		a := filepath.Join(from, e.Name())
		if _, err := loadDoc(a); err != nil {
			continue
		}
		b := filepath.Join(to, e.Name())
		for i := 2; exists(b); i++ {
			b = filepath.Join(to, fmt.Sprintf("%s_%d", e.Name(), i))
		}
		err := os.Rename(a, b)
		if err != nil { // autre disque : on copie, l'ancien reste
			left = true
			err = os.CopyFS(b, os.DirFS(a))
		}
		if err != nil {
			for _, m := range done { // retour à l'état de départ
				if !exists(m.a) {
					os.Rename(m.b, m.a)
				} else {
					os.RemoveAll(m.b) // copie faite à l'instant, l'original est là
				}
			}
			if exists(a) {
				os.RemoveAll(b)
			}
			return "", fmt.Errorf("Les notes n'ont pas pu être déplacées, rien n'a changé : %w", err)
		}
		done = append(done, move{a, b})
	}
	notesDir, conf.Notes = to, to
	for _, m := range done {
		d, err := loadDoc(m.b)
		if err != nil {
			continue
		}
		fix := func(p string) string {
			for _, x := range done {
				if strings.HasPrefix(p, x.a+string(filepath.Separator)) {
					return x.b + p[len(x.a):]
				}
			}
			return p
		}
		d.File = fix(d.File)
		cuts := d.Notes
		if d.Draft != nil {
			cuts = append(cuts[:len(cuts):len(cuts)], *d.Draft)
		}
		for _, n := range cuts {
			if n.Cut != nil {
				n.Cut.File = fix(n.Cut.File)
			}
		}
		if _, err := store(m.b, d); err != nil {
			return "", err
		}
	}
	writeIndex()
	writeAtomic(filepath.Join(from, "INDEX.md"), []byte("# Notes déplacées\n\nLes notes sont maintenant dans : "+to+"\nPour Claude : lire INDEX.md dans ce dossier-là.\n"))
	clear(folders)
	if left {
		return "Tes notes ont été copiées sur l'autre disque. L'ancien dossier est resté en place, l'app ne s'en sert plus.", nil
	}
	return "", nil
}

func exists(p string) bool { _, err := os.Lstat(p); return err == nil }
