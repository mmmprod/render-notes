// Ici, sous Linux et sans frais : l'app ne montre que les dossiers choisis et ce qu'ils contiennent ; on en change dans « Réglages » sans perdre une note.
// Usage : node dossiers.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn, execFileSync } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', T = maison + '/Tout', A = T + '/Film A', B = T + '/Film B', C = maison + '/Autre disque', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 100 secondes'); process.exit(1) }, 1e5).unref()
  fs.rmSync(maison, { recursive: true, force: true })
  const poser = f => { fs.mkdirSync(path.dirname(f), { recursive: true }); execFileSync('ffmpeg', ['-y', '-v', 'error', '-f', 'lavfi', '-i', 'testsrc=s=320x180:r=24:d=1', '-pix_fmt', 'yuv420p', '-metadata', 'title=' + path.basename(f), f]) }
  ;[A + '/a notee.mp4', A + '/fond/a libre.mp4', B + '/b notee.mp4', B + '/b libre.mp4', C + '/c notee.mp4', C + '/c libre.mp4', maison + '/jamais donne.mp4'].forEach(poser)
  // réponses à la fenêtre de Windows, dans l'ordre : tout, l'autre disque, le film A (déjà compris dans tout), le film A à la place de tout, puis tout de nouveau
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: T + ':' + C, ANNOTER_FOLDER: [T, C, A, A, T].join(':'), ANNOTER_BIN: maison + '/Corbeille' } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0]); await p.evaluate(() => api('/api/settings', { same: false })) /* ses vidéos sont des copies d'une même : meme.js s'occupe de la reprise */
    const noms = async () => (await p.locator('#recents .carte:visible b').allInnerTexts()).sort().join(' | ')
    const montre = async (quoi, attendu) => { await p.waitForFunction(() => !liste); for (let i = 0; i < 30 && await noms() !== attendu; i++) await pause(100); vrai(quoi + ' : ' + await noms(), await noms() === attendu) }
    const ligne = d => p.locator('#ouChercher .chemin', { has: p.getByText(d, { exact: true }) }), bouton = (d, t) => ligne(d).getByRole('button', { name: t, exact: true })
    const suivis = async () => (await p.locator('#ouChercher .chemin span').allInnerTexts()).join(' | '), dits = () => p.locator('#toast').innerText()
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    await montre('le dossier choisi et ce qu\'il contient, rien d\'autre', 'a libre.mp4 | a notee.mp4 | b libre.mp4 | b notee.mp4')
    await p.locator('#versReglages').click(); await p.locator('#ajouterLieu').click(); await ligne(C).waitFor()
    await montre('un deuxième dossier s\'ajoute', 'a libre.mp4 | a notee.mp4 | b libre.mp4 | b notee.mp4 | c libre.mp4 | c notee.mp4')
    await p.locator('#finReglages').click()
    for (const f of [A + '/a notee.mp4', B + '/b notee.mp4', C + '/c notee.mp4']) {
      await p.locator('.carte', { hasText: path.basename(f) }).click(); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, path.basename(f))
      await p.locator('.critere[data-k=lumiere] button').nth(3).click(); await pause(450); await p.evaluate(() => flush()); await p.locator('#retour').click(); await p.locator('#accueil:visible').waitFor()
    }
    const N = T + '/NOTES_RENDUS', ecrit = () => fs.readdirSync(N).filter(d => fs.existsSync(N + '/' + d + '/notes.json')).sort().map(d => d + fs.readFileSync(N + '/' + d + '/notes.json', 'utf8')).join('\n'), avant = ecrit()
    vrai('trois vidéos notées', avant.split('"lumiere"').length === 4)

    await p.locator('#versReglages').click(); await bouton(C, 'Retirer').click(); await ligne(C).waitFor({ state: 'detached' })
    // la vidéo notée de l'autre disque a sa copie avec les notes : c'est elle qu'on voit, comme une vidéo chargée
    await montre('dossier retiré : plus rien de lui, sauf la vidéo dont l\'app a rangé une copie', 'a libre.mp4 | a notee.mp4 | b libre.mp4 | b notee.mp4 | c notee.mp4'); vrai('et c\'est bien la copie', (await p.locator('.case', { hasText: 'c notee.mp4' }).innerText()).includes('NOTE'))
    vrai('elle dit que les notes sont gardées : ' + await dits(), /notes sont gardées/.test(await dits()))
    await p.locator('#ajouterLieu').click(); await ligne(A).waitFor()
    vrai('ajouter un dossier déjà compris dans un autre : elle le dit : ' + await dits(), (await dits()).includes(T) && /déjà/.test(await dits())); await p.screenshot({ path: travail + '/dossiers_1.png' })
    await bouton(A, 'Retirer').click(); await ligne(A).waitFor({ state: 'detached' })
    vrai('le seul dossier ne se retire pas, il se change', await bouton(T, 'Retirer').isDisabled() && await bouton(T, 'Changer').isEnabled())
    await bouton(T, 'Changer').click(); await ligne(A).waitFor(); vrai('« Changer » prend sa place', await suivis() === A)
    await montre('seulement le nouveau dossier et ses sous-dossiers', 'a libre.mp4 | a notee.mp4 | c notee.mp4')
    await p.screenshot({ path: travail + '/dossiers_2.png' }); await p.locator('#finReglages').click()
    await p.locator('#filtres').getByRole('button', { name: 'Meilleures notes' }).click(); await p.locator('#criteres [role]').first().click()
    await montre('« Meilleures notes » s\'y tient aussi', 'a notee.mp4 | c notee.mp4')
    vrai('aucune note touchée', ecrit() === avant)
    await p.reload(); await p.locator('.carte').first().waitFor(); await montre('encore vrai après une réouverture', 'a libre.mp4 | a notee.mp4 | c notee.mp4')

    fs.renameSync(A + '/a notee.mp4', maison + '/partie.mp4'); await p.evaluate(() => { vus = ''; return lister() }); await montre('une vidéo notée de ce dossier, effacée, reste dans la liste', 'a libre.mp4 | a notee.mp4 | c notee.mp4')
    fs.renameSync(maison + '/partie.mp4', A + '/a notee.mp4')
    await p.locator('#versReglages').click(); await bouton(A, 'Changer').click(); await ligne(T).waitFor()
    await montre('l\'ancien dossier remis : tout revient', 'a libre.mp4 | a notee.mp4 | b libre.mp4 | b notee.mp4 | c notee.mp4'); await p.locator('#finReglages').click()
    vrai('avec leurs notes', await p.locator('.case.traite, .case', { has: p.locator('.carte b', { hasText: 'b notee.mp4' }) }).first().innerText().then(t => t.includes('4')) && ecrit() === avant)
    vrai('aucune erreur dans la page : ' + erreurs.join(' ; '), !erreurs.length)
  } catch (e) { rates++; console.log('NON ' + e.message.split('\n').slice(0, 6).join('\n')); await p?.screenshot({ path: travail + '/dossiers_rate.png' }) }
  await b.close(); srv.kill(); console.log(rates ? `RATÉ : ${rates} points à revoir` : 'Tout est bon.'); process.exit(rates ? 1 : 0)
})()
