package main

import (
	"bytes"
	"path/filepath"
	"strings"
	"testing"
)

func TestRefs(t *testing.T) {
	noise := strings.Repeat("iVBORw0KGgoAAAANSUhEUg", 4<<20/22-3)
	for name, c := range map[string]struct {
		text, path string
		want       bool
	}{
		"html":           {`<img src="A_CHARGER/PREMIERE.png">`, "/s/film/A_CHARGER/PREMIERE.png", true},
		"autre dossier":  {`<img src="A_CHARGER/PREMIERE.png">`, "/s/film/VIEUX/PREMIERE.png", false},
		"json windows":   {`{"f":"C:\\Users\\x\\film\\im\\a b.png"}`, "/s/film/im/a b.png", true},
		"parenthèses":    {`"image (1).png"`, "/s/film/x/image (1).png", true},
		"json accents":   {`"im/\u00e9t\u00e9.png"`, "/s/film/im/été.png", true},
		"adresse":        {`href="im/La%20neige%2C%20%C3%A9t%C3%A9.JPG"`, "/s/film/im/La neige, été.jpg", true},
		"phrase":         {`regarde l'image v3b.webp, elle est bonne`, "/s/film/x/v3b.webp", true},
		"ailleurs":       {`v3b.webp`, "/s/autre/v3b.webp", false},
		"markdown":       {`![x](im/v 2.png)`, "/s/film/im/v 2.png", true},
		"blender":        {"\x00\x01//../im/bois.png\x00\x02", "/s/film/im/bois.png", true},
		"presque":        {`"grand_v1.png"`, "/s/film/x/v1.png", false},
		"fin de morceau": {noise + ` "im/coupure_au_milieu.png"` + noise, "/s/film/im/coupure_au_milieu.png", true},
	} {
		refs, err := refsIn(bytes.NewReader([]byte(c.text)))
		if err != nil {
			t.Fatal(err)
		}
		index := map[string][]use{}
		for _, r := range refs {
			index[r.name] = append(index[r.name], use{r.parent, "/s/film", "/s/film/COPILOTE.html", true})
		}
		strong, _ := usedBy(index, filepath.FromSlash(c.path))
		if (strong != "") != c.want {
			t.Errorf("%s : %v, voulu %v, lu %v", name, strong != "", c.want, refs)
		}
	}
	for shift := 0; shift < 40; shift++ { // le nom à cheval sur deux morceaux de lecture
		refs, _ := refsIn(strings.NewReader(strings.Repeat("A", 4<<20-20-shift+10) + `"im/abcdefgh.jpeg"` + strings.Repeat("B", 100)))
		ok := false
		for _, r := range refs {
			ok = ok || r == ref{"abcdefgh.jpeg", "im"}
		}
		if !ok {
			t.Fatalf("décalage %d : %v", shift, refs)
		}
	}
}
