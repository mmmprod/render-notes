//go:build !windows

package main

import (
	"errors"
	"fmt"
	"os"
	"path/filepath"
)

func pickFile(string) string      { return os.Getenv("ANNOTER_PICK") }
func fatal(msg string)            { fmt.Fprintln(os.Stderr, msg); os.Exit(1) }
func openWindow(url string) error { fmt.Println(url); return nil }
func reveal(string)               {}

func pickFolder() string { return os.Getenv("ANNOTER_FOLDER") }
func openBin()           {}

// recycle : hors de Windows, seulement pour les essais.
func recycle(paths []string) error {
	bin := os.Getenv("ANNOTER_BIN")
	if bin == "" {
		return errors.New("pas de Corbeille ici")
	}
	for i, p := range paths {
		if err := os.Rename(p, filepath.Join(bin, fmt.Sprint(i, "_", filepath.Base(p)))); err != nil {
			return err
		}
	}
	return nil
}
