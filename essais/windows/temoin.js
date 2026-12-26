// La 1.5 telle quelle, jouée dans Edge à la taille exacte de la page de l'app : ses notes servent de modèle.
// Usage : node temoin.js <réglages.json>, avec programme, rendus, scenario, noms, largeur, hauteur, echelle, sortie, capture, corrige
// Sort avec le code 3 si la 1.5 se fige sur son défaut connu (le plan 1 dessiné avant d'avoir sa place) ; « corrige » change alors ces trois mots de sa page, rien d'autre.
const { chromium } = require('playwright-core'), fs = require('fs'), os = require('os'), path = require('path'), { spawn } = require('child_process')
const r = JSON.parse(fs.readFileSync(process.argv[2], 'utf8')), windows = process.platform === 'win32'
const DEFAUT = 'c=coupe(), h=cv.height/q', CORRIGE = 'c=box1&&coupe(), h=cv.height/q'
const pause = t => new Promise(f => setTimeout(f, t))

;(async () => {
  // La 1.5 ouvre d'habitude sa propre fenêtre Edge. On lui montre un faux Edge, qui ne fait rien : la page ne s'ouvre qu'une fois, ici.
  const maison = fs.mkdtempSync(path.join(os.tmpdir(), 'annoter_'))
  if (windows) { const d = path.join(maison, 'Microsoft', 'Edge', 'Application'); fs.mkdirSync(d, { recursive: true }); fs.copyFileSync('C:\\Windows\\System32\\hostname.exe', path.join(d, 'msedge.exe')) }
  const srv = spawn(r.programme, [], { stdio: 'inherit', env: { ...process.env, 'ProgramFiles(x86)': maison, LOCALAPPDATA: maison, USERPROFILE: maison, HOME: maison, XDG_CACHE_HOME: maison, ANNOTER_NOTES: path.join(r.rendus, 'NOTES_RENDUS') } })
  let b
  try {
    let adresse
    for (let i = 0; i < 200 && !adresse; i++, await pause(50))
      for (const port of [47813, 38471, 28417]) { const v = await fetch(`http://127.0.0.1:${port}/api/ping`).then(x => x.text(), () => ''); if (v.startsWith('annoter')) { adresse = `http://127.0.0.1:${port}/`; console.log(v + ', ' + adresse); break } }
    if (!adresse) throw new Error('la 1.5 ne répond pas')
    b = await chromium.launch({ channel: windows ? 'msedge' : undefined, headless: !windows, args: ['--autoplay-policy=no-user-gesture-required'] })
    console.log('navigateur : ' + b.version())
    const p = await b.newPage({ viewport: { width: r.largeur, height: r.hauteur }, deviceScaleFactor: r.echelle }), erreurs = []
    const figee = new Promise((_, non) => p.on('pageerror', e => { console.log('erreur dans la page de la 1.5 : ' + e.stack); erreurs.push(e.message); pause(3000).then(() => p.screenshot({ path: r.capture })).finally(() => non(Object.assign(new Error(e.message), { figee: e.message.includes("'x0'") }))) }))
    figee.catch(() => { })
    if (r.corrige) await p.route(adresse, async q => { const h = await (await q.fetch()).text(); if (h.split(DEFAUT).length !== 2) throw new Error('ligne à corriger introuvable'); await q.fulfill({ contentType: 'text/html; charset=utf-8', body: h.replace(DEFAUT, CORRIGE) }) })
    await p.goto(adresse); await pause(500)
    await p.evaluate(d => api('/api/settings', { places: [d] }).then(() => { vus = ''; return lister() }), r.rendus)
    const vu = await Promise.race([figee, p.evaluate(`(${fs.readFileSync(r.scenario, 'utf8')}\n)(${JSON.stringify(r.noms)})`)])
    if (erreurs.length) throw new Error('erreurs de page : ' + erreurs.join(' | '))
    await p.screenshot({ path: r.capture }); fs.writeFileSync(r.sortie, JSON.stringify(vu, null, 1))
  } finally {
    if (b) await b.close()
    srv.kill(); await pause(500); fs.rmSync(maison, { recursive: true, force: true, maxRetries: 10 })
  }
})().catch(e => { console.log('ARRÊT : ' + e.message); process.exitCode = e.figee ? 3 : 1 })
