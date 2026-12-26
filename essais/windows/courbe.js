// Dessine les relevés de l'épreuve « durée ». Usage : node courbe.js <relevés.csv> <image.png> <fin de la chauffe, en minutes> <mémoire permise, en Mo>
const { chromium } = require('playwright-core'), fs = require('fs')
const [csv, png, chauffe, permise] = process.argv.slice(2)
const r = fs.readFileSync(csv, 'utf8').trim().split('\n').slice(1).map(l => l.split(';').map(Number))
const L = 1100, G = 70, D = 170, fin = Math.max(1, r[r.length - 1][0]), x = m => (G + m / fin * (L - G - D)).toFixed(1)
const nombre = n => Math.round(n).toLocaleString('fr-FR'), texte = (X, Y, t, plus = '') => `<text x="${X}" y="${Y}" ${plus}>${t}</text>`

function panneau(haut, h, titre, series, limite) {
  const max = Math.max(limite || 0, ...series.flatMap(s => s.v)) * 1.08, pas = [1, 2, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000, 2000, 5000, 10000].find(p => max / p <= 5) || max, y = v => (haut + h - v / max * h).toFixed(1)
  let s = texte(G, haut - 14, titre, 'class="titre"') + `<rect x="${x(0)}" y="${haut}" width="${x(Math.min(+chauffe, fin)) - x(0)}" height="${h}" fill="#f3f3f3"/>`
  for (let v = 0; v <= max; v += pas) s += `<line x1="${G}" x2="${L - D}" y1="${y(v)}" y2="${y(v)}" stroke="#e4e4e4"/>` + texte(G - 8, +y(v) + 4, nombre(v), 'text-anchor="end"')
  if (limite) s += `<line x1="${G}" x2="${L - D}" y1="${y(limite)}" y2="${y(limite)}" stroke="#666" stroke-width="1.5" stroke-dasharray="6 4"/>` + texte(L - D + 10, +y(limite) + 4, 'permis : ' + nombre(limite) + ' Mo')
  for (const { v, nom, couleur } of series) s += `<polyline fill="none" stroke="${couleur}" stroke-width="2" stroke-linejoin="round" stroke-linecap="round" points="${v.map((e, i) => x(r[i][0]) + ',' + y(e)).join(' ')}"/>` + texte(L - D + 10, +y(v[v.length - 1]) + 4, nom + nombre(v[v.length - 1]), 'class="bout"')
  return s
}
const col = i => r.map(l => l[i]), bas = 640
let s = panneau(50, 300, 'Mémoire privée, en Mo', [{ v: r.map(l => l[1] + l[2]), nom: 'total : ', couleur: '#257de0' }, { v: col(2), nom: 'écran web : ', couleur: '#f47230' }, { v: col(1), nom: 'app : ', couleur: '#00b894' }], +permise)
  + panneau(400, 90, 'Poignées ouvertes', [{ v: col(3), nom: '', couleur: '#257de0' }]) + panneau(545, 70, 'Programmes', [{ v: col(4), nom: '', couleur: '#257de0' }])
const minutes = [1, 2, 5, 10].find(p => fin / p <= 8) || 20
for (let m = 0; m <= fin; m += minutes) s += texte(x(m), bas, m, 'text-anchor="middle"')
s += texte(L - D + 24, bas, 'minutes') + texte(+x(0) + 6, 66, 'chauffe')

;(async () => {
  const b = await chromium.launch({ channel: process.platform === 'win32' ? 'msedge' : undefined })
  try {
    const p = await b.newPage({ viewport: { width: L, height: 660 }, deviceScaleFactor: 2 })
    await p.setContent(`<style>body{margin:0;background:#fff}text{font:13px system-ui,"Segoe UI",sans-serif;fill:#666}.titre{font-size:15px;font-weight:600;fill:#191919}.bout{fill:#191919}</style><svg width="${L}" height="660">${s}</svg>`)
    await p.screenshot({ path: png })
  } finally { await b.close() }
})().catch(e => { console.log('ARRÊT : ' + e.message); process.exitCode = 1 })
