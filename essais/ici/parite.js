// Ici, sous Linux et sans frais : le même travail dans la 1.5 (Go) et dans le nouveau noyau (C#), puis tout est comparé.
// Usage : node parite.js <programme 1.5> <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [temoin, noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', dossier = maison + '/Rendus', notes = dossier + '/NOTES_RENDUS'
const pause = t => new Promise(f => setTimeout(f, t))
const NOMS = { video: 'essai une minute.mp4', autre: 'essai deux, été.mp4', fixe: 'essai image.png' }

async function jouer(nom, programme) {
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(dossier, { recursive: true })
  let t = Date.now() / 1000 - 9e4; for (const f of [NOMS.fixe, NOMS.autre, NOMS.video]) { fs.copyFileSync(videos + '/' + f, dossier + '/' + f); fs.utimesSync(dossier + '/' + f, t, t += 60) }
  const srv = spawn(programme, [], { env: { ...process.env, HOME: maison, XDG_CACHE_HOME: maison + '/.cache', ANNOTER_NOTES: notes, ANNOTER_DONNES: dossier, ANNOTER_FOLDER: dossier } })
  let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log(nom + ', serveur : ' + d))
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] })
  try {
    for (let i = 0; i < 100 && !url.includes('\n'); i++) await pause(50)
    const p = await b.newPage({ viewport: { width: 1600, height: 860 } }), erreurs = []
    p.on('pageerror', e => erreurs.push(e.message)); p.on('console', m => m.type() === 'error' && erreurs.push(m.text()))
    await p.goto(url.trim()); await pause(500)
    await p.evaluate(d => { if (typeof reglages === 'function') return api('/api/settings', { places: [d] }).then(() => { vus = ''; return lister() }) }, dossier)
    const debut = Date.now(), vu = await p.evaluate(`(${fs.readFileSync(__dirname + '/../scenario.js', 'utf8').replace(/^(\/\/.*\n)+/, '')})(${JSON.stringify(NOMS)})`)
    console.log(nom + ' : scénario joué en ' + Math.round((Date.now() - debut) / 1000) + ' s' + (erreurs.length ? ', erreurs de page : ' + erreurs.join(' | ') : ''))
    await p.screenshot({ path: travail + '/' + nom + '.png' })
    if (nom === 'nouveau') { const v = await p.evaluate(() => $('version') ? $('version').textContent + ' | ' + document.title : 'rien'); if (v !== 'Version 2.9.4 | Render Notes 2.9.4') throw new Error('numéro de version pas visible : ' + v) }
    fs.rmSync(travail + '/' + nom, { recursive: true, force: true }); fs.cpSync(notes, travail + '/' + nom, { recursive: true })
    return vu
  } finally { await b.close(); srv.kill() }
}

const DATE = /\d{4}-\d\d-\d\d \d\d:\d\d:\d\d/g
const fichiers = (d, r = '') => fs.readdirSync(d + r, { withFileTypes: true }).flatMap(e => e.isDirectory() ? fichiers(d, r + '/' + e.name) : [r + '/' + e.name]).sort()

function comparer(a, b) {
  const A = fichiers(a), B = fichiers(b); let ko = 0; const non = m => { ko++; console.log('KO  ' + m) }
  for (const f of A.filter(f => !B.includes(f))) non('manque : ' + f)
  for (const f of B.filter(f => !A.includes(f))) non('en trop : ' + f)
  for (const f of A.filter(f => B.includes(f))) {
    let x = fs.readFileSync(a + f), y = fs.readFileSync(b + f)
    if (!f.endsWith('.jpg')) { x = Buffer.from(x.toString().replace(DATE, 'DATE')); y = Buffer.from(y.toString().replace(DATE, 'DATE').replace(/Qualité graphique|Cohérence et logique|- (?:Fidèle à ma demande|Rendu du décor|Fidélité objets et décor|Fidélité du comédien) : n\/a(?:\n|\\n)/g, m => m[0] === 'Q' ? 'Qualité du rendu' : m[0] === 'C' ? 'Cohérence' : '')) /* les critères renommés et ajouté depuis */ }
    if (x.equals(y)) { console.log('OK  ' + f + ', ' + x.length + ' octets'); continue }
    let i = 0; while (x[i] === y[i]) i++
    non(f + ' : premier écart à l\'octet ' + i + (f.endsWith('.jpg') ? '' : '\n    1.5  …' + JSON.stringify(x.toString('utf8', Math.max(0, i - 60), i + 60)) + '\n    app  …' + JSON.stringify(y.toString('utf8', Math.max(0, i - 60), i + 60))))
  }
  return ko
}

(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en cinq minutes'); process.exit(1) }, 3e5).unref()
  fs.mkdirSync(travail, { recursive: true })
  const a = await jouer('temoin', temoin); fs.writeFileSync(travail + '/temoin.json', JSON.stringify(a, null, 1))
  if (!noyau || process.argv[3] === '-') return console.log(a.join('\n'))
  const b = await jouer('nouveau', noyau); fs.writeFileSync(travail + '/nouveau.json', JSON.stringify(b, null, 1))
  let ko = comparer(travail + '/temoin', travail + '/nouveau')
  a.forEach((x, i) => { if (x !== b[i]) { ko++; console.log('KO  à l\'écran :\n    1.5  ' + x + '\n    app  ' + b[i]) } }); if (a.length === b.length) console.log((ko ? '' : 'OK  ') + 'à l\'écran : ' + a.length + ' constats')
  console.log(ko ? ko + ' ÉCART(S)' : 'IDENTIQUE'); process.exitCode = ko ? 1 : 0
})().catch(e => { console.log('ARRÊT : ' + e.message.split('\n').slice(0, 6).join('\n')); process.exitCode = 1 })
