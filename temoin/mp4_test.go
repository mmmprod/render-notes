package main

import (
	"math"
	"os"
	"os/exec"
	"sort"
	"strconv"
	"strings"
	"testing"
)

// Compare l'index lu à celui de ffprobe : ANNOTER_VIDEOS="a.mp4|b.mov" go test
func TestIndexContreFfprobe(t *testing.T) {
	list := os.Getenv("ANNOTER_VIDEOS")
	if list == "" {
		t.Skip("ANNOTER_VIDEOS vide")
	}
	for _, p := range strings.Split(list, "|") {
		out, err := exec.Command("ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "packet=pts_time", "-of", "csv=p=0", p).Output()
		if err != nil {
			t.Fatal(p, err)
		}
		var want []float64
		for _, l := range strings.Fields(string(out)) {
			if v, err := strconv.ParseFloat(strings.Trim(l, ","), 64); err == nil {
				want = append(want, v)
			}
		}
		sort.Float64s(want)
		got, err := readVideoInfo(p)
		if err != nil {
			t.Error(p, err)
			continue
		}
		if len(got.PTS) != len(want) {
			t.Errorf("%s : %d images lues, ffprobe %d", p, len(got.PTS), len(want))
			continue
		}
		worst := 0.0
		for i := range want {
			worst = max(worst, math.Abs((got.PTS[i]-got.PTS[0])-(want[i]-want[0])))
		}
		t.Logf("%s %s : %d images, écart max %.6f s, départ %.4f / %.4f", p, got.Codec, len(want), worst, got.PTS[0], want[0])
		if worst > 0.001 {
			t.Errorf("%s : écart %.6f", p, worst)
		}
	}
}
