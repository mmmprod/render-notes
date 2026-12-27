// Des centaines de notes tirées au hasard, anciennes et bizarres comprises, envoyées à la 1.5 puis au nouveau noyau :
// mêmes réponses, mêmes fichiers. Usage : node hasard.js <programme 1.5> <serveur d'essai du noyau> <vidéos> <travail> [combien] [graine]
const fs = require('fs'), path = require('path'), { spawn } = require('child_process'), { createHash } = require('crypto')
const [temoin, noyau, videos, travail] = process.argv.slice(2, 6).map(p => path.resolve(p)), combien = +(process.argv[6] || 600), graine = +(process.argv[7] || 1)
const maison = travail + '/maison_hasard', dossier = maison + '/Rendus', notes = dossier + '/NOTES_RENDUS'
const FICHIERS = ['essai une minute.mp4', 'essai deux, été.mp4', 'essai image.png'], sha = b => createHash('sha1').update(b).digest('hex')
const DATE = /\d{4}-\d\d-\d\d \d\d:\d\d:\d\d/g, net = t => t.replace(DATE, 'DATE').replace(/Qualité graphique|Cohérence et logique|- (?:Fidèle à ma demande|Rendu du décor|Fidélité objets et décor|Fidélité du comédien) : n\/a(?:\n|\\n)/g, m => m[0] === 'Q' ? 'Qualité du rendu' : m[0] === 'C' ? 'Cohérence' : '')
  .replace(/(\n|\\n)(?:(?!\n|\\n).)*_zoom(?:avant)?\.jpg(?:(?!\n|\\n).)*/g, '') // le détail net d'une note dont le tracé est effacé s'en va, la 1.5 le gardait : cette seule ligne et ce seul fichier ne se comparent pas ici
const range = v => Array.isArray(v) ? v.map(range) : v && typeof v === 'object' ? Object.fromEntries(Object.keys(v).sort().map(k => [k, range(v[k])])) : v

function tirages(g) {
  const u = () => { g |= 0; g = g + 0x6D2B79F5 | 0; let t = Math.imul(g ^ g >>> 15, 1 | g); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296 }
  const n = k => Math.floor(u() * k), un = l => l[n(l.length)], oui = p => u() < p, liste = (k, f) => Array.from({ length: n(k + 1) }, f)
  const mots = ['', ' ', 'La main', 'été', 'l\'œil fixe', '👁', '\n', '\n\n', '\t', '"guillemets"', '\\', '<b>', '&amp;', '\u2028', '\u0000', '\u0085', '\u00a0', '\ufffd', '- x', '## Note 3', '%d', '{0}', '日本', 'e\u0301', '\r\n', '\u001f', '\ufeff']
  const texte = () => liste(6, () => un(mots)).join(un(['', ' ']))
  const reel = () => un([() => 0, () => u(), () => u() * 100, () => -u() / 50, () => 1 + u() / 50, () => 1e-7 * u(), () => u() * 1e22, () => n(1000) / 1000, () => n(1440) / 24, () => 0.05 * n(40), () => 0.00005 + n(1000) / 10000])()
  const instant = () => un([() => 0, () => u() * 60, () => u() * 7200, () => 1e-7 * u(), () => n(1440) / 24, () => n(1500) * 1001 / 30000, () => 0.0005 + n(1000) / 1000])()
  const pos = () => un([() => u(), () => n(1001) / 1000, () => 0, () => 1, () => -0.01, () => 1.02, () => (n(2000) + .5) / 2000])()
  const trace = () => ({ t: un(['trace', 'trace', 'point', 'fleche', '', 'autre']), pts: oui(.05) ? null : liste(oui(.8) ? 6 : 1, () => [pos(), pos()]) })
  const traces = () => oui(.05) ? null : liste(3, trace)
  const raccord = () => ({ ...(oui(.5) ? { file: un(['', '/ailleurs/plan été.mp4', '/ailleurs/plan.PNG', '/ailleurs/sans', 'C:\\Users\\x\\film.mov']) } : {}), frame: n(1500), time: instant(), w: n(3000), h: n(3000), marks: traces(), kinds: oui(.1) ? null : liste(3, () => un(['Il manque', 'Faux raccord dans l\'axe', ' Costume ', '', 'a\u00a0b', 'Saut d\'axe'])) })
  const note = k => ({ n: k, frame: n(oui(.9) ? 1440 : 20000), end: oui(.7) ? null : n(1500), time: instant(), endTime: oui(.5) ? 0 : instant(), marks: traces(), text: texte(), ...(oui(.3) ? { cut: raccord() } : oui(.05) ? { cut: null } : {}) })
  const bilan = () => ({ ...(oui(.7) ? { stars: Object.fromEntries(liste(6, () => [un(['lumiere', 'qualite', 'scene', 'jeu', 'coherence', 'physique', 'inconnu']), un([1, 2, 3, 4, 5, 5, 0, 6, -1])])) } : {}), ...(oui(.2) ? { score: n(11) } : {}), style: oui(.3) ? '' : texte(), why: texte() })
  const abime = d => { // une clé absente, nulle, d'un autre type ou inconnue
    const o = un([d, d, ...(d.notes || []), ...(d.notes || []).map(x => x.cut).filter(Boolean), ...(d.grade ? [d.grade] : [])]), k = un(Object.keys(o)); if (k === 'size' || k === 'file') return
    un([() => delete o[k], () => delete o[k], () => { o[k] = null }, () => { o[k] = 'texte' }, () => { o[k] = 1.5 }, () => { o[k] = {} }, () => { o[k] = [] }, () => { o[k] = true }, () => { o.nouveau = { a: [1] } }])()
  }
  const doc = (f, taille) => { const l = liste(5, (_, i) => note(oui(.95) ? i + 1 : n(200))); const d = { file: f, size: taille, kind: f.endsWith('.png') ? 'image' : 'video', w: oui(.95) ? 1280 : 0, h: 720, fps: un([24, 23.976023976023978, 30, 29.97, reel()]), frames: n(2000), duration: instant(), next: l.length + 1, notes: oui(.03) ? null : l, draft: oui(.6) ? null : note(0), ...(oui(.5) ? { grade: bilan() } : {}), updated: '2026-12-25 18:0' + n(10) + ':00' }; if (oui(.25)) abime(d); return d }
  return { u, n, un, oui, doc }
}

async function jouer(programme) {
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(dossier, { recursive: true }); for (const f of FICHIERS) { fs.copyFileSync(videos + '/' + f, dossier + '/' + f); fs.utimesSync(dossier + '/' + f, 1.7e9, 1.7e9) }
  const srv = spawn(programme, [], { env: { ...process.env, HOME: maison, XDG_CACHE_HOME: maison + '/.cache', ANNOTER_NOTES: notes, ANNOTER_DONNES: dossier, TZ: 'Europe/Paris' } }); let url = ''; srv.stdout.on('data', d => url += d); while (!url.includes('\n')) await new Promise(f => setTimeout(f, 30)); url = new URL(url.trim()).origin
  const vu = [], T = tirages(graine), garde = (quoi, v) => vu.push([quoi, v])
  const envoie = async (chemin, corps, quoi) => { const r = await fetch(url + chemin, { method: corps === undefined ? 'GET' : 'POST', body: corps }), b = Buffer.from(await r.arrayBuffer()), t = net(b.toString()); let v = t; try { const o = JSON.parse(t); delete o.chosen; delete o.last; delete o.rated; for (const x of [...(o.video || []), ...(o.image || [])]) { delete x.done; delete x.mean; delete x.thumb } v = JSON.stringify(range(o)) } catch { } // chosen : la nouvelle app n'a pas de dossiers de départ ; done : la 1.5 ne le dit pas
    if (quoi) garde(quoi, r.status + ' ' + (r.status === 500 ? 'les mots du système' : corps === undefined && !chemin.startsWith('/api') ? (r.ok ? sha(b) : '') : v)); return { r, b, t } }
  const etat = () => { for (const e of fs.readdirSync(notes, { recursive: true }).map(String).sort()) { const p = notes + '/' + e; if (fs.statSync(p).isFile() && !/_zoom(avant)?\.jpg$/.test(e)) garde('fichier ' + e, e.endsWith('.jpg') ? sha(fs.readFileSync(p)) : e === 'INDEX.md' ? net(fs.readFileSync(p, 'utf8')).split('\n').sort().join('\n') : net(fs.readFileSync(p, 'utf8'))) } }
  try {
    await envoie('/api/settings', JSON.stringify({ places: [dossier] }))
    const liste = JSON.parse((await envoie('/api/recents', undefined, 'liste')).t), ids = {}; for (const x of [...liste.video, ...liste.image]) { ids[x.name] = x; await envoie('/api/open', JSON.stringify({ id: x.id }), 'ouvrir ' + x.name) }
    for (let i = 0; i < combien; i++) {
      const f = T.un(FICHIERS), x = ids[f], d = T.doc(dossier + '/' + f, x.size), corps = JSON.stringify(d)
      await envoie('/api/save?id=' + x.id, T.oui(.98) ? corps : corps.slice(0, T.n(corps.length)), i + ' garder ' + corps)
      for (let k = T.n(4); k > 0; k--) { const l = [...(Array.isArray(d.notes) ? d.notes : []), { n: T.n(12), frame: T.n(2000), cut: { frame: T.n(90) } }], n = T.un(l) || {}, avant = T.oui(.3), nom = T.oui(.95) ? 'N' + String(n.n).padStart(2, '0') + '_F' + String(((avant ? n.cut && n.cut.frame : n.frame) || 0) + 1).padStart(4, '0') + '_' + T.un(avant ? ['avant', 'zoomavant'] : ['note', 'zoom', 'brut', 'raccord']) + '.jpg' : T.un(['../../x.jpg', 'N1_F0001_note.jpg', 'N01_F0001_note.jpg\n', 'n01_f0001_note.jpg', 'N٠١_F0001_note.jpg', ''])
        const b = Buffer.from(T.oui(.95) ? [0xFF, 0xD8, T.n(256), T.n(256), T.n(256)] : [0xFF, 0xD8, 1]); await envoie('/api/image?id=' + x.id + '&name=' + encodeURIComponent(nom), b, i + ' image ' + nom); if (T.oui(.3)) await envoie('/image/' + x.id + '/' + encodeURIComponent(nom || 'x'), undefined, i + ' relire ' + nom) }
      if (T.oui(.2)) await envoie('/api/open', JSON.stringify({ id: x.id }), i + ' rouvrir ' + f)
      if (i % 10 === 9) etat()
    }
    await envoie('/api/save?id=inconnu', '{}', 'inconnu'); await envoie('/api/open', '{"id":"inconnu"}', 'ouvrir inconnu'); await envoie('/api/open', '{"path":"/rien.mp4"}', 'ouvrir absent'); await envoie('/api/open', 'x', 'ouvrir illisible'); await envoie('/api/settings', '{"places":["/rien"]}', 'dossier absent'); await envoie('/api/settings', JSON.stringify({ folded: { image: true, video: false } }), 'plis')
    return vu
  } finally { srv.kill() }
}

(async () => {
  const a = await jouer(temoin), b = await jouer(noyau); let ko = 0
  if (a.length !== b.length) { ko++; console.log('KO  ' + a.length + ' constats dans la 1.5, ' + b.length + ' ici') }
  for (let i = 0; i < a.length; i++) if (!b[i] || a[i][0] !== b[i][0] || a[i][1] !== b[i][1]) { ko++; if (ko > 12) continue; const [q, x] = a[i], y = b[i] ? b[i][1] : ''; let k = 0; while (x[k] === y[k] && k < x.length) k++
    console.log('KO  ' + q.slice(0, 700) + (b[i] && b[i][0] !== q ? '\n    (autre pas : ' + b[i][0].slice(0, 200) + ')' : '') + '\n    1.5  …' + JSON.stringify(x.slice(Math.max(0, k - 80), k + 120)) + '\n    app  …' + JSON.stringify(y.slice(Math.max(0, k - 80), k + 120))) }
  const codes = {}; for (const [q, v] of a) if (!q.startsWith('fichier')) codes[v.slice(0, 3)] = (codes[v.slice(0, 3)] || 0) + 1
  console.log((ko ? ko + ' ÉCART(S)' : 'IDENTIQUE') + ' sur ' + a.length + ' constats (réponses : ' + JSON.stringify(codes) + '), graine ' + graine); process.exitCode = ko ? 1 : 0
})().catch(e => { console.log('ARRÊT : ' + (e.stack || e)); process.exitCode = 1 })
