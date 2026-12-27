// Ici, sous Linux et sans frais : la nouvelle app au premier lancement, puis charger, faire le ménage et changer de dossier,
// par les vrais boutons de la page. Usage : node ecran.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', N = maison + '/Nouveau', B = maison + '/Autre disque', pause = t => new Promise(f => setTimeout(f, t))
const vrai = (q, b) => { if (!b) throw new Error(q); console.log('OK  ' + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en une minute'); process.exit(1) }, 6e4).unref()
  fs.rmSync(maison, { recursive: true, force: true }); for (const d of [R + '/suite', maison + '/Ailleurs', N, B, maison + '/Corbeille']) fs.mkdirSync(d, { recursive: true })
  fs.copyFileSync(videos + '/essai deux, été.mp4', maison + '/Ailleurs/dehors.mp4'); fs.copyFileSync(videos + '/essai une minute.mp4', R + '/dedans.mp4')
  for (let k = 0; k < 24; k++) { fs.copyFileSync(videos + '/essai image.png', `${R}/suite/i${k}.png`); fs.utimesSync(`${R}/suite/i${k}.png`, 1e9, 1e9) } fs.utimesSync(R + '/suite', 1e9, 1e9)
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: [R, B, N].join(':'), ANNOTER_FOLDER: [R, B, N].join(':'), ANNOTER_PICK: maison + '/Ailleurs/dehors.mp4', ANNOTER_BIN: maison + '/Corbeille' } })
  let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] })
  try {
    for (let i = 0; i < 100 && !url.includes('\n'); i++) await pause(50)
    const p = await b.newPage({ viewport: { width: 1600, height: 860 } }), erreurs = []; p.setDefaultTimeout(8000)
    p.on('pageerror', e => erreurs.push(e.message))
    const photo = n => p.screenshot({ path: `${travail}/ecran_${n}.png` }), toast = () => p.locator('#toast').textContent(), noms = () => p.locator('#recents .carte b').allTextContents()
    // l'app attend ce mot pour effacer l'image de lancement
    await p.addInitScript(() => { window.dits = []; window.chrome = { webview: { postMessage: m => dits.push([m, $('accueil').hidden, $('recents').childElementCount]) } } })
    await p.goto(url.trim()); try {
    // premier lancement : aucun dossier donné
    await p.getByRole('button', { name: 'Choisir mon dossier' }).waitFor(); await photo('1_premier_lancement')
    vrai('au premier lancement, l\'app demande un dossier', (await noms()).length === 0)
    await p.waitForFunction(() => dits.length); vrai('la page le dit une fois, quand son accueil est dessiné', await p.evaluate(() => dits.length === 1 && dits[0][0] === 'pret' && !dits[0][1] && dits[0][2] > 0))
    await p.locator('#ouvrir').click(); await p.locator('#toast:visible').waitFor(); vrai('charger sans dossier : elle dit quoi faire', (await toast()).startsWith('Ajoute d\'abord un dossier'))
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    vrai('le dossier choisi se montre', (await noms()).includes('dedans.mp4')); await photo('2_liste')
    // un second dossier, ailleurs, dans les réglages
    fs.copyFileSync(videos + '/essai deux, été.mp4', B + '/ailleurs.mp4'); await p.locator('#versReglages').click(); await p.locator('#ajouterLieu').click(); await p.locator('.carte b', { hasText: 'ailleurs.mp4' }).waitFor(); await photo('2b_deux_dossiers')
    vrai('un second dossier s\'ajoute dans les réglages, et les deux se montrent', (await noms()).includes('dedans.mp4') && (await p.locator('#ouChercher span').allTextContents()).join(' ; ') === `${R} ; ${B}`); await p.locator('#finReglages').click()
    // le bouton violet
    await p.locator('#ouvrir').click(); await p.waitForFunction(() => cur && !$('attente').textContent && !$('toast').hidden)
    vrai('la vidéo du dehors s\'ouvre et sa copie est rangée', (await toast()).startsWith('Copie rangée') && fs.existsSync(R + '/NOTES_RENDUS/dehors/dehors.mp4') && fs.existsSync(maison + '/Ailleurs/dehors.mp4')); await photo('3_chargee')
    await p.locator('#retour').click(); await p.locator('#accueil:visible').waitFor()
    // ce que fait l'app quand un fichier est glissé sur elle
    await p.evaluate(() => ouvrir({ drop: true })); await p.waitForFunction(() => cur && !$('attente').textContent); vrai('un fichier glissé s\'ouvre de la même façon', await p.title() === 'dehors.mp4'); await p.locator('#retour').click()
    // le ménage
    await p.locator('#versMenage').click(); await p.getByRole('button', { name: 'Tout jeter' }).first().waitFor(); await photo('4_menage')
    await p.getByRole('button', { name: 'Tout jeter' }).first().click(); vrai('rien ne part au premier clic', fs.readdirSync(R + '/suite').length === 24)
    await p.getByRole('button', { name: 'Oui, 24 images à la Corbeille' }).click(); await p.waitForFunction(() => !$('toast').hidden && $('toast').textContent.includes('Corbeille'))
    vrai('24 images à la Corbeille', fs.readdirSync(R + '/suite').length === 0 && fs.readdirSync(maison + '/Corbeille').length === 24); await p.locator('#finMenage').click()
    // changer le dossier des notes
    await p.locator('#versReglages').click(); await p.locator('#changerNotes').click(); await p.waitForFunction(n => $('ouNotes').textContent === n, N + '/NOTES_RENDUS'); await photo('5_reglages')
    vrai('les notes ont suivi', fs.existsSync(N + '/NOTES_RENDUS/dehors/notes.json') && fs.existsSync(N + '/NOTES_RENDUS/dehors/dehors.mp4') && !fs.existsSync(R + '/NOTES_RENDUS/dehors'))
    vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
    } catch (e) { try { await photo('echec') } catch { } ; throw new Error(e.message + ' ; erreurs de page : ' + erreurs.join(' | ')) } } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
