// Un raccord commencé dans une vidéo et fini dans une autre qui a déjà un brouillon. Dans la 1.5, si l'image du plan 1
// tarde à s'écrire, l'écran dessine un plan 1 pas encore placé et la vidéo ne répond plus. Le retard est provoqué ici.
// Usage : node brouillon.js <serveur> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [serveur, videos, travail] = process.argv.slice(2).map(p => path.resolve(p)), maison = travail + '/maison_brouillon', dossier = maison + '/Rendus'
const pause = t => new Promise(f => setTimeout(f, t))
;(async () => {
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(dossier, { recursive: true }); for (const f of fs.readdirSync(videos)) fs.copyFileSync(videos + '/' + f, dossier + '/' + f)
  const srv = spawn(serveur, [], { env: { ...process.env, HOME: maison, XDG_CACHE_HOME: maison + '/.cache', ANNOTER_DONNES: dossier, ANNOTER_NOTES: dossier + '/NOTES_RENDUS' } }); let url = ''; srv.stdout.on('data', d => url += d); while (!url.includes('\n')) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), p = await b.newPage({ viewport: { width: 1600, height: 860 } }), erreurs = []
  p.on('pageerror', e => erreurs.push(e.message)); p.setDefaultTimeout(8000)
  try {
    await p.goto(url.trim()); await p.evaluate(d => api('/api/settings', { places: [d] }).then(() => { vus = ''; return lister() }), dossier)
    const ouvre = async n => { await p.click(`.carte:has-text("${n}")`); await p.waitForFunction(n => cur && document.title.startsWith(n) && !$('attente').textContent && !$('salle').hidden, n); await pause(500) }
    const retour = async () => { await pause(600); await p.click('#retour'); await p.waitForSelector('.carte'); await pause(300) }
    await ouvre('essai une minute'); await p.evaluate(() => aller(899)); await pause(300); await p.mouse.click(500, 300); await p.keyboard.type('pas fini'); await retour()
    await ouvre('essai deux'); await p.click('#raccord'); await pause(500); await retour()
    await p.route('**/api/image*', async r => { await pause(700); await r.continue() })
    await ouvre('essai une minute'); await pause(1500); await p.evaluate(() => { aller(999) }); await pause(1500)
    const v = await p.evaluate(() => ({ image: ici() + 1, occupe: busy, plan1: $('plan1').textContent, notes: cur.doc.notes.length }))
    const bon = !erreurs.length && !v.occupe && v.image === 1000 && v.plan1.includes('essai deux') && v.notes === 1
    console.log((bon ? 'OK  ' : 'KO  ') + 'raccord vers un rendu qui a un brouillon : ' + JSON.stringify(v) + (erreurs.length ? ', erreurs de page : ' + erreurs.join(' | ') : '')); process.exitCode = bon ? 0 : 1
  } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('ARRÊT : ' + e.message.split('\n')[0]); process.exitCode = 1 })
