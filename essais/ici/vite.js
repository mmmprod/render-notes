// Ici, sous Linux et sans frais : sur une grande liste, un clic sur un filtre répond aussitôt, sans relire le disque ; et cliqué, décliqué, recliqué très vite, seul le dernier choix compte.
// Usage : node vite.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', pause = t => new Promise(f => setTimeout(f, t)), DOSSIERS = 3000, IMAGES = 45000, FILMS = 900
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 110 secondes'); process.exit(1) }, 1.1e5).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  const dossier = i => R + '/d' + i % 60 + '/s' + i % DOSSIERS, film = fs.readFileSync(videos + '/essai deux, été.mp4'), petit = fs.readFileSync(videos + '/../meme/prise 480.mp4'), date = (f, i) => fs.utimesSync(f, 1.79e9 - i * 60, 1.79e9 - i * 60)
  for (let i = 0; i < DOSSIERS; i++) fs.mkdirSync(dossier(i), { recursive: true })
  for (let i = 0; i < IMAGES; i++) { const f = dossier(i) + '/image_' + i + '.png'; fs.writeFileSync(f, 'x'); date(f, i + 9) }
  for (let i = 0; i < FILMS; i++) { const f = dossier(i * 7) + '/film_' + String(i).padStart(3, '0') + '.mp4'; fs.writeFileSync(f, i % 3 ? film : petit); fs.appendFileSync(f, Buffer.alloc(8 + i)); date(f, i) }
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(30000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0])
    let t0 = Date.now(); await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor(); console.log('    première liste en ' + (Date.now() - t0) + ' ms')
    // trente prises jugées, sans passer par la salle
    await p.evaluate(async () => { const l = (await api('/api/recents?video=30')).video.slice(0, 30); let i = 0; for (const v of l) { const r = await api('/api/open', { id: v.id }); r.doc.grade = { style: '', why: '', decision: ['garde', 'refuse', 'refait'][i % 3], stars: { jeu: 1 + i % 5, lumiere: 1 + i * 2 % 5 } }; await api('/api/save?id=' + r.id, r.doc); i++ } const vraie = api; api = (p, ...x) => p.startsWith('/api/look') ? Promise.resolve(true) : vraie(p, ...x); vus = ''; await lister() }) // la recherche des mêmes plans tourne pendant ce temps, comme chez les gens, sans rien reprendre
    await p.waitForFunction(() => !liste); await pause(3000); console.log('    recherche des mêmes plans en route : ' + await p.evaluate(() => !!jumelle))
    const demandes = []; p.on('request', r => { const u = new URL(r.url()).pathname; if (u.startsWith('/api/') && u !== '/api/vignette' && u !== '/api/same') demandes.push(u) })
    // du clic à l'image suivante, dans la page
    const clic = q => p.evaluate(async q => { const n = () => $('recents').querySelector('.pli small')?.textContent || $('recents').textContent, avant = n(), t = performance.now(), b = document.querySelector(q); b.click(); while (n() === avant && performance.now() - t < 20000) await new Promise(f => setTimeout(f)); await new Promise(f => requestAnimationFrame(() => setTimeout(f))); return [Math.round(performance.now() - t), n()] }, q)
    console.log('    tailles : ' + await p.evaluate(() => { const c = {}; for (const v of (typeof parcours === 'undefined' ? { video: [] } : parcours).video) { const t = v.thumb || v.dim; c[t] = (c[t] || 0) + 1 } return JSON.stringify(c) }))
    const lents = []; for (const [nom, q] of [['On garde', '[data-f=garde]'], ['et On garde pas', '[data-f=refuse]'], ['sans On garde', '[data-f=garde]'], ['Tout montrer', '#toutMontrer'], ['À décider', '[data-f=""]'], ['et 480p', '[data-t="480p"]'], ['sans À décider', '[data-f=""]'], ['Tout montrer', '#toutMontrer'], ['Jeu d\'acteur', '#criteres [data-k=jeu]'], ['Tout montrer', '#toutMontrer']]) { const [ms, n] = await clic(q); if (ms > 300) lents.push(nom); console.log('    ' + nom + ' : ' + ms + ' ms, ' + n) }
    vrai('chaque clic répond en moins de 300 ms' + (lents.length ? ', sauf ' + lents.join(', ') : ''), !lents.length)
    vrai('et sans rien redemander au disque : ' + (demandes.join(' ') || 'rien'), !demandes.length)
    // cocher, décocher, recocher, en deux secondes
    const fin = await p.evaluate(async () => { const t = performance.now(), l = ['[data-f=garde]', '[data-t="480p"]', '#criteres [data-k=jeu]', '[data-f=refuse]', '#criteres [data-k=lumiere]', '[data-f=""]', '[data-t="720p"]'].map(q => document.querySelector(q)); let n = 0; while (performance.now() - t < 2000) { l[n++ % l.length].click(); await new Promise(f => setTimeout(f, 12)) } $('toutMontrer').click(); document.querySelector('[data-f=garde]').click(); const u = performance.now(); await new Promise(f => requestAnimationFrame(() => setTimeout(f))); return { n, ms: Math.round(performance.now() - u), dit: $('recents').querySelector('.pli small').textContent, cartes: document.querySelectorAll('#recents .carte').length, gardees: document.querySelectorAll('#recents .carte.garde').length, films: document.querySelectorAll('video').length } })
    console.log('    ' + JSON.stringify(fin)); vrai(fin.n + ' clics en deux secondes : le dernier choix est à l\'écran aussitôt', fin.n > 60 && fin.ms < 300 && fin.cartes === 10 && fin.gardees === 10)
    await pause(1500); vrai('et il y reste', await p.locator('#recents .carte').count() === 10 && await p.locator('[data-f=garde]').getAttribute('aria-pressed') === 'true')
    vrai('aucune erreur dans la page : ' + erreurs.join(' | '), !erreurs.length)
  } catch (e) { rates++; console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n') + (erreurs.length ? ' ; page : ' + erreurs.join(' | ') : '')); if (p) await p.screenshot({ path: travail + '/vite_echec.png' }).catch(() => {}) }
  await b.close(); srv.kill(); console.log(rates ? 'RATÉ : ' + rates + ' points à revoir' : 'Tout est bon.'); process.exit(rates ? 1 : 0)
})()
