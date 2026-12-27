// Ici, sous Linux et sans frais : charger une vidéo du dehors, changer de dossiers, faire le grand ménage. La 1.5 (Go) et
// le nouveau noyau (C#) partent des mêmes fichiers et reçoivent les mêmes demandes : réponses et disque doivent être les mêmes.
// Le nouveau noyau ne voit que les dossiers donnés, comme l'app enfermée : la vidéo du dehors ne lui arrive que par la fenêtre de Windows.
// Usage : node complet.js <programme 1.5> <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const fs = require('fs'), path = require('path'), zlib = require('zlib'), { spawn } = require('child_process')
const [temoin, noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', A = maison + '/Autre', N = maison + '/Nouveau', D = '/dev/shm/annoter-autre-disque', corbeille = maison + '/Corbeille'
const notes = R + '/NOTES_RENDUS', dehors = maison + '/Ailleurs/hors, été.mp4', pause = t => new Promise(f => setTimeout(f, t))

let octets = 0
const JOUR = 86400, maintenant = Math.floor(Date.now() / 1000)
function poser(p, contenu, jours) { fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, contenu ?? Buffer.alloc(100 + ++octets * 7, 7)); const t = maintenant - jours * JOUR - octets; fs.utimesSync(p, t, t) }
const bruit = n => 'iVBORw0KGgoAAAANSUhEUg'.repeat(Math.ceil(n / 22)).slice(0, n)
const sauter = Buffer.from('5e2a4d1804000000abcdabcd', 'hex') // la table que Blender pose après ses morceaux

function preparer() {
  for (const d of [maison, D]) fs.rmSync(d, { recursive: true, force: true })
  octets = 0; for (const d of [R, A, N, D, corbeille]) fs.mkdirSync(d, { recursive: true })
  const vraie = fs.readFileSync(videos + '/essai deux, été.mp4')
  poser(dehors, vraie, 1); poser(R + '/rendu un.mp4', null, 3); poser(R + '/film/rendu un.mp4', null, 4); poser(A + '/loin.mp4', vraie, 5); poser(R + '/plan. .png', null, 6)
  // ce qu'un texte cite, et comment
  const cas = {
    html: ['<img src="A_CHARGER/PREMIERE.png">', 'film/A_CHARGER/PREMIERE.png'], 'autre dossier': ['<img src="A_CHARGER/SECONDE.png">', 'film/VIEUX/SECONDE.png'],
    'json windows': ['{"f":"C:\\\\Users\\\\x\\\\film\\\\im\\\\a b.png"}', 'film/im/a b.png'], parentheses: ['"image (1).png"', 'film/x/image (1).png'],
    'json accents': ['"im/\\u00e9t\\u00e9.png"', 'film/im/été.png'], adresse: ['href="im/La%20neige%2C%20%C3%A9t%C3%A9.JPG"', 'film/im/La neige, été.jpg'],
    phrase: ['regarde l\'image v3b.webp, elle est bonne', 'film/x/v3b.webp'], ailleurs: ['v4b.webp', 'autre/v4b.webp'], markdown: ['![x](im/v 2.png)', 'film/im/v 2.png'],
    blender: ['\x00\x01//../im/bois.png\x00\x02', 'film/im/bois.png'], presque: ['"grand_v1.png"', 'film/x/v1.png'], entite: ['src="im/a&amp;b.png"', 'film/im/a&b.png'],
    pourcent: ['"im/50% net.png"', 'film/im/50% net.png'], remonte: ['src="../haut.png"', 'film/haut.png'], 'fin de morceau': [bruit(4 << 20) + ' "im/coupure_au_milieu.png"' + bruit(4 << 20), 'film/im/coupure_au_milieu.png'],
    latin: [Buffer.from([0x22, 0x69, 0x6d, 0x2f, 0xe9, 0x74, 0xe9, 0x20, 0x6c, 0x2e, 0x70, 0x6e, 0x67, 0x22]), 'film/im/l.png'], video: ['src="extrait.mov"', 'film/extrait.mov.png']
  }
  for (const [nom, [texte, image]] of Object.entries(cas)) { poser(`${R}/cas ${nom}/film/COPILOTE.html`, texte, 40); poser(`${R}/cas ${nom}/${image}`, null, 40) }
  for (let k = 0; k < 40; k++) { poser(`${R}/decale/d${k}.txt`, bruit((4 << 20) - 10 - k) + `"im/decale${k}.jpeg"` + 'B'.repeat(100), 40); poser(`${R}/decale/im/decale${k}.jpeg`, null, 40) }
  // textes comprimés, et textes abîmés
  poser(R + '/montage/film.prproj', zlib.gzipSync('<a>C:\\x\\montage\\im\\monte.png</a>'), 40); poser(R + '/montage/im/monte.png', null, 40)
  poser(R + '/3d/scene.blend', Buffer.concat([zlib.zstdCompressSync(bruit(9 << 20)), zlib.zstdCompressSync('\0//tex/bois.jpg\0'), sauter]), 40); poser(R + '/3d/tex/bois.jpg', null, 40)
  poser(R + '/3d/brut.blend', '\0//tex/pierre.jpg\0', 40); poser(R + '/3d/tex/pierre.jpg', null, 40); poser(R + '/3d/ancien.blend', zlib.gzipSync('\0//tex2/mur.jpg\0'), 40); poser(R + '/3d/tex2/mur.jpg', null, 40)
  poser(R + '/3d/casse.prproj', Buffer.concat([Buffer.from([0x1f, 0x8b, 8, 0, 0, 0, 0, 0, 0, 3]), Buffer.alloc(300, 0xff)]), 40); poser(R + '/3d/casse.blend', Buffer.concat([Buffer.from([0x28, 0xb5, 0x2f, 0xfd]), Buffer.alloc(300, 0xff)]), 40)
  poser(R + '/3d/vide.txt', '', 40)
  // des dossiers d'images de toutes sortes
  for (let k = 0; k < 25; k++) { poser(`${R}/suite vieille/i${k}.png`, null, 30); poser(`${R}/suite fraiche/i${k}.png`, null, 2); poser(`${R}/touche hier/t${k}.png`, null, 30); poser(`${R}/melange/m${String(k).padStart(2, '0')}.png`, null, 30) }
  for (let k = 0; k < 3; k++) poser(`${R}/peu/p${k}.png`, null, 30)
  poser(R + '/melange/COPILOTE_2.json', '{"a":"m03.png","b":"m07.png"}', 30); poser(R + '/melange/journal.md', 'voir m05.png et m03.png', 30)
  for (const d of ['node_modules', '.cache', '_to_delete_1']) poser(`${R}/${d}/non.png`, null, 30)
  poser(R + '/vieilles notes/notes.json', '{}', 30); poser(R + '/vieilles notes/NOTES.md', '', 30); poser(R + '/vieilles notes/images/N01_F0001_note.jpg', null, 30)
  poser(N + '/NOTES_RENDUS/loin/deja la.txt', 'x', 30)
  const dater = (d, j) => { for (const e of fs.readdirSync(d, { withFileTypes: true })) if (e.isDirectory()) dater(d + '/' + e.name, e.name === 'touche hier' ? 1 : j); const t = maintenant - j * JOUR; fs.utimesSync(d, t, t) }
  dater(R, 30); dater(A, 30)
}

async function lancer(programme, plus) {
  const srv = spawn(programme, [], { env: { ...process.env, HOME: maison, XDG_CACHE_HOME: maison + '/.cache', ANNOTER_NOTES: '', ANNOTER_DONNES: [R, A, N, D].join(':'), ANNOTER_FOLDER: A, ...plus } })
  let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 200 && !url.includes('\n'); i++) await pause(50)
  const base = url.trim().split('?')[0].replace(/\/$/, '')
  return { arret: () => new Promise(f => { srv.on('exit', f); srv.kill() }), api: async (chemin, corps, brut) => { const r = await fetch(base + chemin, corps === undefined ? {} : { method: 'POST', body: brut ? corps : JSON.stringify(corps) }); const j = await r.json(); return r.ok ? j : { refus: r.status, ...j } } }
}

async function jouer(nom, programme) {
  preparer()
  const vu = []
  const NEUF = ['done', 'noted', 'files', 'last', 'mean', 'rated', 'thumb'] // ce que l'app dit en plus depuis la 1.5
  const ranger = v => Array.isArray(v) ? v.map(ranger) : v && typeof v === 'object' ? Object.fromEntries(Object.keys(v).filter(k => nom === 'temoin' || !NEUF.includes(k)).sort().map(k => [k, k === 'mod' && v[k] > maintenant - 60 ? 'à l\'instant' : ranger(v[k])])) : v
  const dit = (quoi, v) => { v = ranger(v); vu.push([quoi, JSON.stringify(v, null, 1).replace(/\d{4}-\d\d-\d\d \d\d:\d\d:\d\d/g, 'DATE').replace(/La vidéo ou l'image n'est plus à sa place : (.*?)\. Tes notes sont gardées dans [^"]*/g, 'Fichier introuvable : $1').replace(/Qualité graphique|Cohérence et logique|- (?:Fidèle à ma demande|Rendu du décor|Fidélité objets et décor|Fidélité du comédien) : n\/a(?:\n|\\n)/g, m => m[0] === 'Q' ? 'Qualité du rendu' : m[0] === 'C' ? 'Cohérence' : '')]); return v }
  let { api, arret } = await lancer(programme, { ANNOTER_PICK: dehors, ANNOTER_BIN: corbeille })
  try {
    const reglages = async q => { const r = await api('/api/settings', q); delete r.chosen; return r }
    const groupe = async id => (await api('/api/menage/dossier?id=' + id) || []).map(({ id, name, size, reason, hold }) => ({ id, name, size, reason, hold })) // ce que la page en lit
    const liste = async () => { const r = await api('/api/recents?video=99&image=999'); for (const l of [r.video, r.image]) l.sort((a, b) => a.id < b.id ? -1 : 1) // l'ordre est éprouvé par parite.js
      return { ...r, par: Object.fromEntries([...r.video, ...r.image].map(x => [x.dir + '/' + x.name, x.id])) } }
    const plan = (n, frame, plus) => ({ n, frame, end: null, time: frame / 24, endTime: 0, marks: [{ t: 'point', pts: [[.5, .25]] }], text: 'note ' + n, ...plus })
    const doc = (r, l, plus) => ({ ...r.doc, w: 640, h: 360, fps: 24, frames: 48, duration: 2, next: l.length + 1, notes: l, draft: null, ...plus })
    const jpg = Buffer.concat([Buffer.from([0xff, 0xd8]), Buffer.alloc(500, 3), Buffer.from([0xff, 0xd9])])

    if (nom === 'temoin') await reglages({ notes: R }) // la 1.5 part d'un autre dossier de départ
    dit('dossiers', await reglages({ places: [R, A] }))
    let l = dit('liste au départ', await liste())
    // la vidéo du dehors, par le bouton violet
    let a = dit('charger la vidéo du dehors', await api('/api/open', { dialog: true, win: 'w' }))
    if (a.refus) return vu
    dit('sa note', await api('/api/save?id=' + a.id, doc(a, [plan(1, 3)]))); dit('son image', await api(`/api/image?id=${a.id}&name=N01_F0004_note.jpg`, jpg, true))
    a = dit('la recharger', await api('/api/open', { dialog: true, win: 'w' })); dit('l\'original est intact', fs.statSync(dehors).size)
    // d'autres rendus : dans le dossier des notes, puis en dehors
    let b = dit('ouvrir de la liste', await api('/api/open', { id: l.par['Rendus/rendu un.mp4'], win: 'w' }))
    dit('raccord avec la vidéo chargée', await api('/api/save?id=' + b.id, doc(b, [plan(1, 9, { cut: { file: a.doc.file, frame: 2, time: .1, w: 640, h: 360, marks: [], kinds: ['Lumière'] } })], { grade: { stars: { jeu: 4 }, style: '', why: 'bien' } })))
    dit('même nom, autre vidéo', await api('/api/open', { id: l.par['Rendus/film/rendu un.mp4'], win: 'w' }))
    let c = dit('ouvrir d\'un autre dossier', await api('/api/open', { id: l.par['Autre/loin.mp4'], win: 'w' })); dit('sa note', await api('/api/save?id=' + c.id, doc(c, [plan(1, 1)], { draft: plan(2, 5, { cut: { file: a.doc.file, frame: 1, time: 0, w: 1, h: 1, marks: [], kinds: [] } }) })))
    dit('image au nom à points', await api('/api/open', { id: l.par['Rendus/plan. .png'], win: 'w' }))
    for (const q of [{ path: 'x.txt' }, { path: R + '/absent.mp4' }, { path: R }, { id: 'zz' }]) dit('refus ' + JSON.stringify(q), await api('/api/open', { ...q, win: 'w' }))
    l = dit('liste après', await liste())
    // le grand ménage
    for (const n of ['Rendus/cas html/film/A_CHARGER/PREMIERE.png', 'Rendus/melange/m03.png', 'Rendus/melange/m05.png', 'Rendus/peu/p1.png', 'Rendus/rendu un.mp4', 'Rendus/NOTES_RENDUS/loin/loin.mp4']) dit('sert-il ? ' + n, await api('/api/usage?id=' + l.par[n]))
    dit('sert-il ? inconnu', await api('/api/usage?id=zz'))
    let m = dit('ménage', await api('/api/menage')); const dossier = d => m.groups.find(g => g.dir === d)
    for (const g of m.groups) dit('dossier ' + g.dir, await groupe(g.id))
    dit('dossier inconnu', await groupe('zz'))
    dit('jeter un dossier sûr', await api('/api/throw', { group: dossier('Rendus/suite vieille').id })); dit('il est vide', await groupe(dossier('Rendus/suite vieille').id))
    dit('jeter les autres du mélange', await api('/api/throw', { group: dossier('Rendus/melange').id })); dit('restent', await groupe(dossier('Rendus/melange').id))
    dit('jeter deux images choisies', await api('/api/throw', { ids: [l.par['Rendus/melange/m03.png'], l.par['Rendus/peu/p0.png'], 'zz'] })); dit('rien à jeter', await api('/api/throw', { ids: ['zz'] }))
    dit('jeter la copie et l\'originale', await api('/api/throw', { ids: [l.par['Rendus/NOTES_RENDUS/loin/loin.mp4']], twins: true })); dit('la rouvrir', await api('/api/open', { id: l.par['Rendus/NOTES_RENDUS/loin/loin.mp4'], win: 'w' }))
    dit('jeter une vidéo seule', await api('/api/throw', { ids: [l.par['Rendus/film/rendu un.mp4']], twins: true }))
    dit('ménage, encore', await api('/api/menage'))
    // changer le dossier des notes
    dit('notes : même dossier', await reglages({ notes: R })); dit('notes : dossier absent', await reglages({ notes: maison + '/Rendus/absent' })); dit('notes : dans les notes', await reglages({ notes: notes + '/rendu un' }))
    dit('notes ailleurs', await reglages({ notes: N })); dit('vieux numéro', await api('/api/save?id=' + b.id, doc(b, [])))
    dit('liste, notes ailleurs', l = await liste()); b = dit('rouvrir', await api('/api/open', { id: l.par['Rendus/rendu un.mp4'], win: 'w' })); if (b.refus) return vu
    dit('notes sur un autre disque', { ...await reglages({ notes: D }), warn: 'à lire à part' }); dit('liste, autre disque', l = await liste()); b = dit('rouvrir', await api('/api/open', { id: l.par['Rendus/rendu un.mp4'], win: 'w' }))
    dit('retirer un dossier', { ...await reglages({ places: [R] }), warn: 'depuis la 2.9.4, l\'app dit que les notes restent : voir dossiers.js' }); dit('dossier absent', await reglages({ places: [R, maison + '/Rendus/absent'] })); dit('plier', await reglages({ folded: { image: true } })); dit('montrer', [await api('/api/reveal?id=' + b.id, {}), await api('/api/bin', {})])
    // le lendemain, sans Corbeille, et la fenêtre de Windows fermée sans rien choisir
    await arret(); ({ api, arret } = await lancer(programme, { ANNOTER_PICK: '', ANNOTER_BIN: '' }))
    dit('réglages, le lendemain', await reglages()); l = dit('liste, le lendemain', await liste()); dit('fenêtre refermée', await api('/api/open', { dialog: true, win: 'w' }))
    const sans = await api('/api/throw', { ids: [l.par['Rendus/peu/p1.png']] }); dit('sans Corbeille', [sans.gone, sans.asked, sans.error !== '', fs.existsSync(R + '/peu/p1.png')])
    return vu
  } finally {
    await arret()
    for (const [de, vers] of [[maison, nom], [D, nom + '/autre disque']]) { if (vers === nom) fs.rmSync(travail + '/' + nom, { recursive: true, force: true }); fs.cpSync(de, travail + '/' + vers, { recursive: true, filter: p => !p.includes('/.cache') || p.includes(R) }) }
    fs.rmSync(D, { recursive: true, force: true })
  }
}

const fichiers = (d, r = '') => fs.readdirSync(d + r, { withFileTypes: true }).flatMap(e => e.isDirectory() ? [r + '/' + e.name + '/', ...fichiers(d, r + '/' + e.name)] : [r + '/' + e.name]).sort()
const lire = f => { const b = fs.readFileSync(f); if (f.endsWith('INDEX.md')) return b.toString().replace(/\d{4}-\d\d-\d\d \d\d:\d\d:\d\d/g, 'DATE').split('\n').sort().join('\n') // dans la même seconde, l'ordre n'est pas dit
  return /\.(json|md)$/.test(f) ? b.toString().replace(/\d{4}-\d\d-\d\d \d\d:\d\d:\d\d/g, 'DATE').replace(/Qualité graphique|Cohérence et logique|- (?:Fidèle à ma demande|Rendu du décor|Fidélité objets et décor|Fidélité du comédien) : n\/a(?:\n|\\n)/g, m => m[0] === 'Q' ? 'Qualité du rendu' : m[0] === 'C' ? 'Cohérence' : '') : b.toString('latin1') }
const ecart = (x, y) => { let i = 0; while (i < x.length && x[i] === y[i]) i++; return '\n    1.5  …' + x.slice(Math.max(0, i - 200), i + 160).replace(/\n */g, ' ') + '\n    app  …' + y.slice(Math.max(0, i - 200), i + 160).replace(/\n */g, ' ') }

// Le disque se remplit au mauvais moment : rien de perdu, rien de changé, aucun reste.
async function pannes() {
  const etat = d => fichiers(d).map(f => f + (f.endsWith('/') ? '' : ' ' + fs.readFileSync(d + f).toString('latin1').length)).join('\n'), vrai = (q, b) => { if (!b) throw new Error('panne : ' + q) }
  preparer(); fs.rmSync(N + '/NOTES_RENDUS', { recursive: true })
  let { api, arret } = await lancer(noyau, { ANNOTER_PICK: dehors, ANNOTER_BIN: corbeille })
  await api('/api/settings', { places: [R, A] }); const l = await api('/api/recents?video=9')
  for (const v of l.video) await api('/api/open', { id: v.id }); await api('/api/open', { dialog: true }); await arret()
  const avant = etat(notes)
  ;({ api, arret } = await lancer(noyau, { ANNOTER_PICK: dehors, ANNOTER_BIN: corbeille, ANNOTER_PANNE: '/loin/' }))
  let r = await api('/api/settings', { notes: D }); vrai('le déplacement devait échouer', r.refus === 409 && r.error.includes('rien n\'a changé')); vrai('notes changées', etat(notes) === avant); vrai('restes : ' + etat(D), etat(D) === '/NOTES_RENDUS/')
  r = await api('/api/settings'); vrai('le réglage a changé', r.notes === notes); await arret()
  ;({ api, arret } = await lancer(noyau, { ANNOTER_PICK: maison + '/Ailleurs/autre.mp4', ANNOTER_BIN: corbeille, ANNOTER_PANNE: 'chargement-' })); poser(maison + '/Ailleurs/autre.mp4', null, 1); poser(A + '/loin 2.mp4', null, 1)
  r = await api('/api/open', { dialog: true }); vrai('le chargement devait échouer', r.refus === 500 && r.error.startsWith('La vidéo n\'a pas pu être rangée : ')); vrai('restes : ' + etat(notes), etat(notes) === avant)
  r = await api('/api/open', { id: (await api('/api/recents?video=99')).video.find(v => v.name === 'loin 2.mp4').id }); vrai('l\'original devait s\'ouvrir', r.warn.startsWith('La copie n\'a pas pu se faire') && r.doc.file === A + '/loin 2.mp4'); vrai('restes', etat(notes) === avant)
  await arret(); fs.rmSync(D, { recursive: true, force: true }); console.log('OK  pannes : déplacement et chargement interrompus, rien de perdu, aucun reste')
}

// Mieux que la 1.5 : une image citée au bout d'une longue phrase est gardée, et rien ne part si la Corbeille ne peut pas le garder.
async function garanties() {
  const vrai = (q, b) => { if (!b) throw new Error('garantie : ' + q) }, M = maison + '/Garanties', noms = Array.from({ length: 24 }, (_, i) => 'gardée_' + String(i + 1).padStart(3, '0') + '.png')
  fs.rmSync(M, { recursive: true, force: true }); for (const d of ['gardée', 'suite']) { fs.mkdirSync(M + '/' + d, { recursive: true }); for (const n of noms) fs.writeFileSync(M + '/' + d + '/' + n.replace('gardée', d), Buffer.alloc(100)) }
  fs.writeFileSync(M + '/COPILOTE.md', 'La planche du plan 3 part de chacune de ces images, dans cet ordre et sans en sauter une seule : ' + noms.join(', ') + '.')
  const groupe = async (api, nom) => (await api('/api/menage')).groups.find(g => g.dir.endsWith('/' + nom)), reste = nom => fs.readdirSync(M + '/' + nom).length
  fs.rmSync(maison + '/.cache', { recursive: true, force: true })
  let { api, arret } = await lancer(noyau, { ANNOTER_DONNES: M, ANNOTER_BIN: corbeille, ANNOTER_PLACE: '1000' }); await api('/api/settings', { places: [M] })
  const g = await groupe(api, 'gardée'); vrai('24 images citées dans une phrase, ' + g.held + ' gardées', g.held === 24)
  let j = await api('/api/throw', { group: (await groupe(api, 'suite')).id }); vrai('2400 octets dans une Corbeille de 1000 : ' + JSON.stringify(j), j.refus === 409 && j.error.includes('Corbeille') && reste('suite') === 24); await arret()
  ;({ api, arret } = await lancer(noyau, { ANNOTER_DONNES: M, ANNOTER_BIN: corbeille, ANNOTER_PLACE: '0' })); j = await api('/api/throw', { group: (await groupe(api, 'suite')).id }); vrai('sans Corbeille : ' + JSON.stringify(j), j.refus === 409 && reste('suite') === 24); await arret()
  ;({ api, arret } = await lancer(noyau, { ANNOTER_DONNES: M, ANNOTER_BIN: corbeille, ANNOTER_PLACE: '2400' })); j = await api('/api/throw', { group: (await groupe(api, 'suite')).id }); vrai('assez de place : ' + JSON.stringify(j), j.gone === 24 && reste('suite') === 0); await arret()
  fs.rmSync(M, { recursive: true }); console.log('OK  garanties : images citées au bout d\'une phrase gardées, rien ne part sans Corbeille qui le garde')
}

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en cinq minutes'); process.exit(1) }, 3e5).unref()
  fs.mkdirSync(travail, { recursive: true })
  if (process.argv[6] === 'garanties') return garanties()
  const a = await jouer('temoin', temoin); fs.writeFileSync(travail + '/temoin.txt', a.map(x => '## ' + x.join('\n')).join('\n'))
  if (process.argv[3] === '-') return console.log('1.5 : ' + a.length + ' constats, dans ' + travail + '/temoin.txt')
  const b = await jouer('nouveau', noyau); fs.writeFileSync(travail + '/nouveau.txt', b.map(x => '## ' + x.join('\n')).join('\n'))
  let ko = 0, ok = 0; const non = m => { if (++ko <= 25) console.log('KO  ' + m) }
  a.forEach(([q, x], i) => !b[i] ? non('pas joué : ' + q) : x === b[i][1] ? ok++ : non(q + ecart(x, b[i][1])))
  const A1 = fichiers(travail + '/temoin').map(f => f.replace(/^(\/Corbeille\/)\d+_/, '$1')), B1 = fichiers(travail + '/nouveau')
  for (const f of A1.filter(f => !B1.includes(f))) non('manque sur le disque : ' + f)
  for (const f of B1.filter(f => !A1.includes(f))) non('en trop sur le disque : ' + f)
  for (const f of A1.filter(f => B1.includes(f) && !f.endsWith('/') && !f.startsWith('/Corbeille/'))) { const x = lire(travail + '/temoin' + f), y = lire(travail + '/nouveau' + f); x === y ? ok++ : non(f + ecart(x, y)) }
  await pannes(); await garanties()
  console.log(ko ? ko + ' ÉCART(S), ' + ok + ' identiques' : 'IDENTIQUE : ' + ok + ' constats et fichiers'); process.exitCode = ko ? 1 : 0
})().catch(e => { console.log('ARRÊT : ' + e.stack.split('\n').slice(0, 6).join('\n')); process.exitCode = 1 })
