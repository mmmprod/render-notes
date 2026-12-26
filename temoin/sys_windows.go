package main

import (
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"syscall"
	"time"
	"unsafe"
)

var (
	user32   = syscall.NewLazyDLL("user32.dll")
	comdlg32 = syscall.NewLazyDLL("comdlg32.dll")
	shell32  = syscall.NewLazyDLL("shell32.dll")
	ole32    = syscall.NewLazyDLL("ole32.dll")
	kernel32 = syscall.NewLazyDLL("kernel32.dll")
)

type openFileName struct {
	size                      uint32
	owner, instance           uintptr
	filter                    *uint16
	customFilter              *uint16
	maxCustomFilter, filterIx uint32
	file                      *uint16
	maxFile                   uint32
	fileTitle                 *uint16
	maxFileTitle              uint32
	initialDir, title         *uint16
	flags                     uint32
	fileOffset, fileExt       uint16
	defExt                    *uint16
	custData, hook            uintptr
	templateName              *uint16
	reserved                  uintptr
	reserved2, flagsEx        uint32
}

func utf16z(s string) *uint16 {
	u := append(syscall.StringToUTF16(s), 0)
	return &u[0]
}

// pickFile ouvre la fenêtre Windows de choix de fichier, devant l'app.
func pickFile(dir string) string {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()
	owner, _, _ := user32.NewProc("GetForegroundWindow").Call()
	// Filtre : paires libellé / motif séparées par des zéros.
	var filter []uint16
	for _, s := range []string{
		"Vidéos et images", "*.mp4;*.mov;*.m4v;*.webm;*.mkv;*.png;*.jpg;*.jpeg;*.webp",
		"Tous les fichiers", "*.*"} {
		filter = append(filter, syscall.StringToUTF16(s)...)
	}
	filter = append(filter, 0)
	buf := make([]uint16, 32768)
	o := openFileName{owner: owner, filter: &filter[0], file: &buf[0], maxFile: uint32(len(buf)),
		initialDir: utf16z(dir), title: utf16z("Choisir le rendu à annoter"),
		flags: 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008} // explorer, fichier et dossier existants, dossier courant gardé
	o.size = uint32(unsafe.Sizeof(o))
	r, _, _ := comdlg32.NewProc("GetOpenFileNameW").Call(uintptr(unsafe.Pointer(&o)))
	runtime.KeepAlive(filter)
	if r == 0 {
		return ""
	}
	return syscall.UTF16ToString(buf)
}

func fatal(msg string) {
	user32.NewProc("MessageBoxW").Call(0, uintptr(unsafe.Pointer(utf16z(msg))),
		uintptr(unsafe.Pointer(utf16z("Annoter les rendus"))), 0x10)
	os.Exit(1)
}

func openWindow(url string) error {
	args := []string{"--app=" + url, "--user-data-dir=" + filepath.Join(os.Getenv("LOCALAPPDATA"), "AnnoterRendus", "fenetre"),
		"--no-first-run", "--no-default-browser-check", "--start-maximized", "--autoplay-policy=no-user-gesture-required"}
	for _, base := range []string{os.Getenv("ProgramFiles(x86)"), os.Getenv("ProgramFiles"), os.Getenv("LOCALAPPDATA")} {
		for _, exe := range []string{`Microsoft\Edge\Application\msedge.exe`, `Google\Chrome\Application\chrome.exe`} {
			p := filepath.Join(base, exe)
			if _, err := os.Stat(p); base != "" && err == nil {
				return exec.Command(p, args...).Start()
			}
		}
	}
	return exec.Command("rundll32", "url.dll,FileProtocolHandler", url).Start()
}

func reveal(dir string) { exec.Command("explorer.exe", dir).Start() }

// La structure doit faire 152 octets, comme OPENFILENAMEW en 64 bits.
var _ [152]byte = [unsafe.Sizeof(openFileName{})]byte{}

// call appelle une méthode d'un objet COM par son rang dans sa table.
func call(o unsafe.Pointer, n int, a ...uintptr) uintptr {
	f := *(*uintptr)(unsafe.Add(*(*unsafe.Pointer)(o), uintptr(n)*unsafe.Sizeof(uintptr(0))))
	r, _, _ := syscall.SyscallN(f, append([]uintptr{uintptr(o)}, a...)...)
	return r
}

// pickFolder ouvre la fenêtre Windows de choix de dossier, devant l'app.
func pickFolder() string {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()
	owner, _, _ := user32.NewProc("GetForegroundWindow").Call()
	if r, _, _ := ole32.NewProc("CoInitializeEx").Call(0, 2); r <= 1 {
		defer ole32.NewProc("CoUninitialize").Call()
	}
	class := syscall.GUID{Data1: 0xDC1C5A9C, Data2: 0xE88A, Data3: 0x4DDE, Data4: [8]byte{0xA5, 0xA1, 0x60, 0xF8, 0x2A, 0x20, 0xAE, 0xF7}} // FileOpenDialog
	iface := syscall.GUID{Data1: 0xD57C7288, Data2: 0xD4AD, Data3: 0x4768, Data4: [8]byte{0xBE, 0x02, 0x9D, 0x96, 0x95, 0x32, 0xD9, 0x60}} // IFileOpenDialog
	var o, it unsafe.Pointer
	if r, _, _ := ole32.NewProc("CoCreateInstance").Call(uintptr(unsafe.Pointer(&class)), 0, 1, uintptr(unsafe.Pointer(&iface)), uintptr(unsafe.Pointer(&o))); r != 0 {
		return ""
	}
	defer call(o, 2)
	var opt uint32
	call(o, 10, uintptr(unsafe.Pointer(&opt)))
	call(o, 9, uintptr(opt|0x20|0x40)) // dossiers seulement, sur un disque
	title := utf16z("Choisir un dossier")
	call(o, 17, uintptr(unsafe.Pointer(title)))
	if call(o, 3, owner) != 0 || call(o, 20, uintptr(unsafe.Pointer(&it))) != 0 {
		return ""
	}
	defer call(it, 2)
	var name *uint16
	if call(it, 5, 0x80058000, uintptr(unsafe.Pointer(&name))) != 0 {
		return ""
	}
	defer ole32.NewProc("CoTaskMemFree").Call(uintptr(unsafe.Pointer(name)))
	return syscall.UTF16ToString(unsafe.Slice(name, wcslen(name)+1))
}

func wcslen(p *uint16) (n int) {
	for *(*uint16)(unsafe.Add(unsafe.Pointer(p), n*2)) != 0 {
		n++
	}
	return
}

type fileOp struct { // SHFILEOPSTRUCTW
	owner    uintptr
	what     uint32
	from, to *uint16
	flags    uint16
	aborted  int32
	names    uintptr
	title    *uint16
}

var _ [56]byte = [unsafe.Sizeof(fileOp{})]byte{}

var binChecked = map[string]bool{} // disques dont la Corbeille a été vérifiée

// inBin compte ce que contient la Corbeille d'un disque.
func inBin(root string) int64 {
	q := struct {
		size        uint32
		bytes, many int64
	}{size: 24}
	if r, _, _ := shell32.NewProc("SHQueryRecycleBinW").Call(uintptr(unsafe.Pointer(utf16z(root))), uintptr(unsafe.Pointer(&q))); r != 0 {
		return -1
	}
	return q.many
}

func toBin(paths []string) error {
	var list []uint16
	for _, p := range paths {
		list = append(list, syscall.StringToUTF16(p)...)
	}
	list = append(list, 0)
	owner, _, _ := user32.NewProc("GetForegroundWindow").Call()
	// Annulable, sans question, sauf si Windows s'apprête à effacer pour de bon.
	o := fileOp{owner: owner, what: 3, from: &list[0], flags: 0x40 | 0x10 | 0x4 | 0x400 | 0x4000}
	r, _, _ := shell32.NewProc("SHFileOperationW").Call(uintptr(unsafe.Pointer(&o)))
	runtime.KeepAlive(list)
	if r != 0 || o.aborted != 0 {
		return fmt.Errorf("Windows n'a pas tout mis à la Corbeille (code %d).", r)
	}
	return nil
}

// recycle met des fichiers à la Corbeille. Avant le premier de chaque disque, un petit fichier d'essai
// doit bien y arriver : sinon rien n'est jeté, car Windows effacerait pour de bon.
func recycle(paths []string) error {
	runtime.LockOSThread()
	defer runtime.UnlockOSThread()
	if r, _, _ := ole32.NewProc("CoInitializeEx").Call(0, 2); r <= 1 {
		defer ole32.NewProc("CoUninitialize").Call()
	}
	byDisk := map[string][]string{}
	for _, p := range paths {
		byDisk[filepath.VolumeName(p)+`\`] = append(byDisk[filepath.VolumeName(p)+`\`], p)
	}
	for root, l := range byDisk {
		if !binChecked[root] {
			if t, _, _ := kernel32.NewProc("GetDriveTypeW").Call(uintptr(unsafe.Pointer(utf16z(root)))); t != 3 {
				return fmt.Errorf("Le disque %s n'a pas de Corbeille : rien n'a été jeté.", root)
			}
			try := filepath.Join(filepath.Dir(l[0]), "essai_corbeille_annoter.txt")
			if err := os.WriteFile(try, []byte("Fichier d'essai de l'app Annoter les rendus. Tu peux le supprimer."), 0o644); err != nil {
				return err
			}
			before := inBin(root)
			toBin([]string{try})
			ok := false
			for i := 0; i < 20 && !ok; i++ {
				now := inBin(root)
				if ok = !exists(try) && (now > before && before >= 0 || now == 1 && before < 0); !ok {
					time.Sleep(100 * time.Millisecond)
				}
			}
			os.Remove(try)
			if !ok {
				return fmt.Errorf("La Corbeille du disque %s ne répond pas : rien n'a été jeté.", root)
			}
			binChecked[root] = true
		}
		for len(l) > 0 {
			n := min(len(l), 200)
			if err := toBin(l[:n]); err != nil {
				return err
			}
			l = l[n:]
		}
	}
	return nil
}

func openBin() { exec.Command("explorer.exe", "shell:RecycleBinFolder").Start() }
