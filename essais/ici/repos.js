// La fenêtre réduite : la page rend ses vidéos et ses images, puis tout revient au même endroit, au pixel près, vingt fois de suite.
// Usage : node repos.js <serveur> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [serveur, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const dit = (bon, quoi) => { console.log((bon ? 'OK  ' : 'KO  ') + quoi); if (!bon) rates++ }
const partie = async part => {
  const maison = travail + '/maison_repos_' + part, dossier = maison + '/Rendus'
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(dossier, { recursive: true }); for (const f of fs.readdirSync(videos)) fs.copyFileSync(videos + '/' + f, dossier + '/' + f)
  for (let i = 0; i < 12; i++) { fs.copyFileSync(videos + '/essai deux, été.mp4', dossier + `/copie ${i}.mp4`); fs.appendFileSync(dossier + `/copie ${i}.mp4`, Buffer.alloc(8 + i)) }
  const srv = spawn(serveur, [], { env: { ...process.env, HOME: maison, XDG_CACHE_HOME: maison + '/.cache', ANNOTER_DONNES: dossier, ANNOTER_NOTES: dossier + '/NOTES_RENDUS' } }); let url = ''; srv.stdout.on('data', d => url += d); while (!url.includes('\n')) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), p = await b.newPage({ viewport: { width: 1600, height: 860 } }), erreurs = []
  const juge = await b.newPage()
  p.on('pageerror', e => erreurs.push(e.message)); p.setDefaultTimeout(8000)
  try {
    await p.goto(url.trim()); await p.evaluate(d => api('/api/settings', { places: [d] }).then(() => { vus = ''; return lister() }), dossier)
    const etat = () => p.evaluate(() => JSON.stringify({ ici: ici(), shown, busy, want, z, px, py, off, saut, texte: $('texte').value, vitesse: el && el.playbackRate, muet: el && el.muted, doc: cur && cur.doc, haut: $('accueil').scrollTop, cap: cap && cap.f, avant: avant && [avant.f, avant.name] }))
    const charges = () => p.evaluate(() => [...document.querySelectorAll('video,img')].filter(m => (m.getAttribute('src') || '').startsWith('/media/')).length)
    // comme l'app : elle redemande jusqu'à ce que la page dorme
    const reduire = async () => { for (let i = 0; i < 100; i++) { if (await p.evaluate(() => dort ? true : (dormir(), false))) return; await pause(50) } throw new Error('la page ne s\'endort pas') }
    const rouvrir = async () => { await p.evaluate(() => reveiller()); await p.waitForFunction(() => !dort && !busy && want == null && [...document.querySelectorAll('.carte:not([hidden]) video[src]')].every(v => v.readyState >= 2 || !v.offsetParent)); await pause(250) }
    // endormie, la copie de l'image est agrandie par un autre filtre que la vidéo : seuls les contours diffèrent, un écran noir changerait tout
    // quelques pixels d'arrondi de bouton varient de 9 sur 255 au plus d'un dessin à l'autre : rien de visible
    const pareil = (a, b, endormie) => a === b || juge.evaluate(async ([l, endormie]) => { const [x, y] = await Promise.all(l.map(async s => { const i = new Image(); i.src = 'data:image/png;base64,' + s; await i.decode(); const c = new OffscreenCanvas(i.width, i.height).getContext('2d'); c.drawImage(i, 0, 0); return c.getImageData(0, 0, i.width, i.height).data })); let n = 0; for (let k = 0; k < x.length; k++) { const e = Math.abs(x[k] - y[k]); if (endormie ? e > 12 : e > 3) n++; if (!endormie && e > 12) return false } return n < (endormie ? x.length / 50 : 200) }, [[a, b], endormie])
    const vingt = async quoi => {
      await p.mouse.move(5, 300); await pause(700)
      const t0 = Date.now(), e0 = await etat(), i0 = (await p.screenshot()).toString('base64'); let bon = true, endormie = true, vide = 0, mieux = ''
      for (let k = 1; k <= 20; k++) {
        await reduire(); vide = Math.max(vide, await charges()); if (k === 1) { const i = (await p.screenshot()).toString('base64'); endormie = part === 'liste' || await pareil(i, i0, true); if (!endormie) fs.writeFileSync(travail + '/repos_endormie.png', Buffer.from(i, 'base64')), fs.writeFileSync(travail + '/repos_avant.png', Buffer.from(i0, 'base64')) } await rouvrir()
        const e = await etat(); let i = (await p.screenshot()).toString('base64'); for (let n = 0; n < 8 && !await pareil(i, i0); n++) { await pause(250); i = (await p.screenshot()).toString('base64') }
        if (e !== e0 || !await pareil(i, i0)) { bon = false; mieux = ', au tour ' + k + (e !== e0 ? '\n   ' + e0 + '\n   ' + e : ' : l\'écran n\'est plus le même'); fs.writeFileSync(travail + '/repos_avant_' + part + '.png', Buffer.from(i0, 'base64')); fs.writeFileSync(travail + '/repos_apres_' + part + '.png', Buffer.from(i, 'base64')); break }
      }
      if (part !== 'liste') dit(endormie, quoi + ' : endormie, l\'écran garde la même image, sans éclair noir au retour')
      dit(bon, quoi + ' : vingt allers-retours, mêmes valeurs et même écran, ' + Math.round((Date.now() - t0) / 1000) + ' s' + mieux); return vide
    }
    await p.waitForSelector('.carte'); await p.waitForFunction(() => [...document.querySelectorAll('#recents .vue>*')].every(m => m.tagName === 'IMG' ? m.complete : m.tagName !== 'VIDEO'), null, { timeout: 30000 }); await pause(500) // toutes les vignettes sont dessinées
    if (part === 'liste') {
    await p.evaluate(() => $('accueil').scrollTop = 260)
    dit(await vingt('liste défilée') === 0, 'liste réduite : aucun média chargé')
    await p.evaluate(() => $('accueil').scrollTop = 0)
    // réduite pendant une ouverture
    await p.route('**/media/*', async r => { await pause(150); await r.continue().catch(() => {}) }); await p.click('.carte:has-text("copie 3")'); await p.waitForFunction(() => ouvre || cur); await reduire(); await p.unroute('**/media/*'); await rouvrir()
    dit(await p.evaluate(() => cur && cur.doc.file.includes('copie 3') && !$('attente').textContent && el.videoWidth > 0), 'réduite pendant l\'ouverture d\'une vidéo : elle est ouverte au retour')
    // la vidéo disparaît pendant que l'app est réduite
    await reduire(); fs.rmSync(dossier + '/copie 3.mp4'); await p.route('**/media/*', r => r.fulfill({ status: 404 })); await p.evaluate(() => reveiller()); await p.waitForFunction(() => !$('accueil').hidden && !$('toast').hidden).catch(async e => { throw new Error('fichier parti : ' + await p.evaluate(() => JSON.stringify({ cur: cur && cur.doc.file, busy, ouvre, dort: !!dort, attente: $('attente').textContent, toast: $('toast').textContent, cache: $('toast').hidden, pret: el && el.readyState, err: el && el.error && el.error.message }))) })
    dit(true, 'vidéo effacée pendant la mise au repos : la liste et un message, « ' + await p.textContent('#toast') + ' »')
    }
    if (part !== 'liste') {
    const ouvrir = async n => { await p.click(`.carte:has-text("${n}")`); await p.waitForFunction(n => cur && document.title.startsWith(n) && !$('attente').textContent && !$('salle').hidden, n); await pause(500) }
    await ouvrir('essai une minute')
    dit(await charges() === 1, 'vidéo ouverte : la liste cachée ne garde aucun média')
    if (part === 'video') {
    await p.evaluate(() => { aller(437) }); await p.waitForFunction(() => shown === 437 && !busy)
    await p.mouse.move(600, 300); await p.mouse.wheel(0, -400); await pause(200)
    await p.keyboard.press('f'); await p.mouse.move(500, 250); await p.mouse.down(); await p.mouse.move(700, 380, { steps: 6 }); await p.mouse.up()
    await p.click('#texte'); await p.keyboard.type('pas fini, au milieu d\'une ph')
    await p.selectOption('#vitesse', { index: 0 }); await p.click('#son')
    await vingt('vidéo zoomée, flèche et texte en cours')
    await p.click('#texte'); await p.keyboard.press('End'); await p.keyboard.type('rase'); await reduire()
    const lu = JSON.parse(fs.readFileSync(fs.readdirSync(dossier + '/NOTES_RENDUS', { recursive: true }).filter(f => /une minute.*notes\.json$/.test(f)).map(f => dossier + '/NOTES_RENDUS/' + f)[0], 'utf8'))
    dit(lu.draft && lu.draft.text.endsWith('phrase') && lu.draft.marks.length === 1, 'réduite juste après une frappe : tout est déjà écrit'); await rouvrir()
    await p.click('#ajouter'); await p.evaluate(() => flush())
    dit(await p.evaluate(() => cur.doc.notes.length === 1 && cur.doc.notes[0].frame === 437), 'la note s\'ajoute après le retour, à la bonne image')
    await p.evaluate(() => { document.activeElement.blur(); aller(100) }); await p.waitForFunction(() => shown === 100 && !busy); await p.keyboard.press(' '); await pause(800); await reduire(); await rouvrir()
    const a = await p.evaluate(() => ({ playing, i: shown })); dit(!a.playing && a.i > 100, 'réduite pendant la lecture : en pause, à l\'image ' + (a.i + 1))
    await p.keyboard.press(' '); await pause(800); const c = await p.evaluate(() => ({ playing, i: shown })); dit(c.playing && c.i > a.i, 'la lecture repart, le compteur la suit'); await p.keyboard.press(' ')
    } else {
    await p.evaluate(() => { aller(100) }); await p.evaluate(() => pose()); await p.click('#raccord'); await pause(500); await p.evaluate(() => { document.activeElement.blur(); aller(900) }); await p.waitForFunction(() => shown === 900 && !busy)
    await vingt('raccord commencé')
    // réduite puis rouverte sans attendre : le dernier geste gagne
    await p.evaluate(() => { for (let i = 0; i < 9; i++) { dormir(); reveiller() } }); await rouvrir(); dit(await p.evaluate(() => !dort && el.getAttribute('src') && shown === 900), 'réduite et rouverte coup sur coup : elle est réveillée')
    }
    }
    dit(!erreurs.length, 'aucune erreur de page' + (erreurs.length ? ' : ' + erreurs.join(' | ') : ''))
  } finally { await b.close(); srv.kill() }
}
Promise.all((process.argv[5] ? [process.argv[5]] : ['liste', 'video', 'raccord']).map(partie)).then(() => { console.log(rates ? rates + ' RATÉS' : 'TOUT EST BON'); process.exitCode = rates ? 1 : 0 }, e => { console.log('ARRÊT : ' + e.message.split('\n').slice(0, 3).join(' ')); process.exit(1) })
