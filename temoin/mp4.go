package main

import (
	"encoding/binary"
	"errors"
	"io"
	"os"
	"sort"
)

// videoInfo : instants exacts de chaque image, lus dans l'index du fichier MP4/MOV.
type videoInfo struct {
	Codec string    `json:"codec"`
	PTS   []float64 `json:"pts"`
	End   float64   `json:"end"`
}

func be32(b []byte) uint32 { return binary.BigEndian.Uint32(b) }
func be64(b []byte) uint64 { return binary.BigEndian.Uint64(b) }

// boxes appelle f pour chaque boîte de b.
func boxes(b []byte, f func(typ string, body []byte)) {
	for len(b) >= 8 {
		size, head := uint64(be32(b)), uint64(8)
		if size == 1 && len(b) >= 16 {
			size, head = be64(b[8:]), 16
		} else if size == 0 {
			size = uint64(len(b))
		}
		if size < head || size > uint64(len(b)) {
			return
		}
		f(string(b[4:8]), b[head:size])
		b = b[size:]
	}
}

func child(b []byte, path ...string) []byte {
	for _, p := range path {
		var found []byte
		boxes(b, func(t string, body []byte) {
			if t == p && found == nil {
				found = body
			}
		})
		if found == nil {
			return nil
		}
		b = found
	}
	return b
}

func readMoov(f *os.File) ([]byte, error) {
	st, err := f.Stat()
	if err != nil {
		return nil, err
	}
	var off int64
	head := make([]byte, 16)
	for off+8 <= st.Size() {
		n, err := f.ReadAt(head, off)
		if err != nil && !(err == io.EOF && n >= 8) {
			return nil, err
		}
		size, h := int64(be32(head)), int64(8)
		if size == 1 {
			size, h = int64(be64(head[8:])), 16
		} else if size == 0 {
			size = st.Size() - off
		}
		if size < h || off+size > st.Size() {
			return nil, errors.New("fichier incomplet")
		}
		if string(head[4:8]) == "moov" {
			if size > 256<<20 {
				return nil, errors.New("index trop gros")
			}
			b := make([]byte, size-h)
			_, err := f.ReadAt(b, off+h)
			if err == io.EOF {
				err = nil
			}
			return b, err
		}
		off += size
	}
	return nil, errors.New("pas d'index MP4")
}

func readVideoInfo(path string) (info *videoInfo, err error) {
	defer func() {
		if recover() != nil {
			info, err = nil, errors.New("index illisible")
		}
	}()
	f, err := os.Open(path)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	moov, err := readMoov(f)
	if err != nil {
		return nil, err
	}
	movieScale := 1000.0
	if m := child(moov, "mvhd"); m != nil {
		if m[0] == 1 {
			movieScale = float64(be32(m[20:]))
		} else {
			movieScale = float64(be32(m[12:]))
		}
	}
	var trak []byte
	boxes(moov, func(t string, b []byte) {
		if t != "trak" || trak != nil {
			return
		}
		if h := child(b, "mdia", "hdlr"); len(h) >= 12 && string(h[8:12]) == "vide" {
			trak = b
		}
	})
	if trak == nil {
		return nil, errors.New("pas de piste vidéo")
	}
	mdhd := child(trak, "mdia", "mdhd")
	var scale float64
	if mdhd[0] == 1 {
		scale = float64(be32(mdhd[20:]))
	} else {
		scale = float64(be32(mdhd[12:]))
	}
	stbl := child(trak, "mdia", "minf", "stbl")
	info = &videoInfo{}
	if s := child(stbl, "stsd"); len(s) >= 16 {
		info.Codec = string(s[12:16])
	}
	stts := child(stbl, "stts")
	if stts == nil || scale == 0 {
		return info, nil
	}
	var ticks []int64
	var t, last int64
	for i, n := 0, int(be32(stts[4:])); i < n; i++ {
		count, delta := int(be32(stts[8+8*i:])), int64(be32(stts[12+8*i:]))
		if len(ticks)+count > 4_000_000 {
			return info, nil
		}
		for ; count > 0; count-- {
			ticks = append(ticks, t)
			t += delta
			last = delta
		}
	}
	if len(ticks) == 0 {
		return info, nil
	}
	if ctts := child(stbl, "ctts"); ctts != nil {
		k := 0
		for i, n := 0, int(be32(ctts[4:])); i < n; i++ {
			count, off := int(be32(ctts[8+8*i:])), int64(int32(be32(ctts[12+8*i:])))
			for ; count > 0 && k < len(ticks); count-- {
				ticks[k] += off
				k++
			}
		}
	}
	// Liste de montage : décalage de départ de la piste.
	var shift float64
	if elst := child(trak, "edts", "elst"); elst != nil {
		step := 12
		if elst[0] == 1 {
			step = 20
		}
		for i, n := 0, int(be32(elst[4:])); i < n; i++ {
			e := elst[8+step*i:]
			var dur float64
			var media int64
			if step == 20 {
				dur, media = float64(be64(e)), int64(be64(e[8:]))
			} else {
				dur, media = float64(be32(e)), int64(int32(be32(e[4:])))
			}
			if media >= 0 {
				shift -= float64(media) / scale
				break
			}
			shift += dur / movieScale
		}
	}
	sort.Slice(ticks, func(i, j int) bool { return ticks[i] < ticks[j] })
	info.PTS = make([]float64, len(ticks))
	for i, v := range ticks {
		info.PTS[i] = float64(v)/scale + shift
	}
	if last == 0 {
		last = int64(scale / 24)
	}
	info.End = info.PTS[len(ticks)-1] + float64(last)/scale
	return info, nil
}
