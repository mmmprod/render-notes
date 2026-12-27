// Ici, sous Linux et sans frais : cocher des filtres sur l'accueil, par choix (garder, ne pas garder, refaire, à décider) et par définition, sans perdre personne.
// Usage : node filtrer.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn, execFileSync } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 100 secondes'); process.exit(1) }, 1e5).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  const poser = (n, i, taille) => { const f = R + '/' + n; execFileSync('ffmpeg', ['-y', '-v', 'error', '-f', 'lavfi', '-i', `testsrc=s=${taille}:r=24:d=2`, ...n.endsWith('webm') ? ['-c:v', 'libvpx', '-b:v', '200k'] : ['-pix_fmt', 'yuv420p', '-c:v', 'libx264', '-preset', 'ultrafast', '-metadata', 'title=' + n], f]); fs.utimesSync(f, 1.79e9 - i * 60, 1.79e9 - i * 60) }
  const tous = { 'garde 480.mp4': '848x480', 'garde 1080.mp4': '1920x1080', 'refuse 720.mp4': '1280x720', 'refait 480.mp4': '854x480', 'etoiles 720.mp4': '720x1280', 'libre 480.mp4': '480x848' }
  Object.entries(tous).forEach(([n, t], i) => poser(n, i, t))
  // vingt-six autres, dont une 4K et un webm tout au fond, derrière « Voir plus »
  poser('base.mp4', 50, '1280x720'); for (let i = 0; i < 25; i++) { const f = R + '/autre ' + String(i).padStart(2, '0') + '.mp4'; fs.copyFileSync(R + '/base.mp4', f); fs.utimesSync(f, 1.79e9 - (51 + i) * 60, 1.79e9 - (51 + i) * 60) }
  poser('fond 4K.mp4', 90, '3840x2160'); poser('fond 1080.webm', 91, '1920x1080'); fs.copyFileSync(videos + '/essai image.png', R + '/photo.png')
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R, ANNOTER_BIN: maison + '/Corbeille' } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0]); await p.evaluate(() => api('/api/settings', { same: false })) /* ses vidéos sont des copies d'une même : meme.js s'occupe de la reprise */
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    const cas = n => p.locator('.case', { has: p.locator('.carte b', { hasText: n }) }), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() })
    const rentrer = async () => { await calme(); await p.locator('#retour').click(); await p.locator('#accueil:visible').waitFor(); await p.waitForFunction(() => !liste) }
    const ouvrir = async n => { await p.evaluate(f => ouvrir({ path: f }), R + '/' + n); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n) }
    const choix = t => p.locator('#decision').getByRole('button', { name: t, exact: true }).click()
    const touche = t => p.locator('#filtres').getByRole('button', { name: t, exact: true }), filtre = async t => { await touche(t).click(); await p.waitForFunction(() => !liste) }
    const noms = async () => (await p.locator('#recents .carte:visible b').allInnerTexts()).sort().join(' | ')
    vrai('les filtres sont là : ' + (await p.locator('#filtres button:visible').allInnerTexts()).join(', '), (await p.locator('#filtres button:visible').allInnerTexts()).join() === 'On garde,On garde pas,On refait,À décider,480p,720p,1080p,4K,Meilleures notes')
    if (rates) throw new Error('pas de filtres')
    for (const [n, t] of [['garde 480.mp4', 'On garde'], ['garde 1080.mp4', 'On garde'], ['refuse 720.mp4', 'On garde pas'], ['refait 480.mp4', 'On refait']]) { await ouvrir(n); await choix(t); await rentrer() }
    await ouvrir('etoiles 720.mp4'); await p.locator('.critere[data-k=lumiere] button').nth(3).click(); await rentrer()
    const depart = await noms()

    await filtre('On garde'); vrai('« On garde » : les deux gardées, rien d\'autre', await noms() === 'garde 1080.mp4 | garde 480.mp4'); await p.screenshot({ path: travail + '/filtrer_1.png' })
    vrai('la touche est allumée', await touche('On garde').getAttribute('aria-pressed') === 'true')
    vrai('le titre dit combien sur combien', (await p.locator('.pli small').first().innerText()) === '2 sur 34')
    await filtre('On refait'); vrai('deux choix cochés s\'ajoutent', await noms() === 'garde 1080.mp4 | garde 480.mp4 | refait 480.mp4')
    await filtre('480p'); vrai('la définition resserre', await noms() === 'garde 480.mp4 | refait 480.mp4'); await p.screenshot({ path: travail + '/filtrer_2.png' })
    await filtre('On garde'); await filtre('On refait'); await p.waitForFunction(() => document.querySelectorAll('#recents .carte').length === 3).catch(() => {}); vrai('définition seule : le format vertical compte aussi : ' + await noms(), await noms() === 'garde 480.mp4 | libre 480.mp4 | refait 480.mp4')
    await filtre('480p'); vrai('tout décoché : la liste d\'avant, à l\'identique', await noms() === depart)
    const fond = (n, avant) => cas(n).locator('.def').evaluate(e => getComputedStyle(e).backgroundColor), voyant = t => touche(t).evaluate(e => getComputedStyle(e, '::before').backgroundColor)
    const [c480, c720, c1080] = [await fond('garde 480.mp4'), await fond('refuse 720.mp4'), await fond('garde 1080.mp4')]
    await filtre('4K'); vrai('une vidéo derrière « Voir plus » est trouvée', await noms() === 'fond 4K.mp4')
    const c4K = await fond('fond 4K.mp4'); vrai('le 1080p et la 4K ont chacun leur couleur, les autres non : ' + [c480, c720, c1080, c4K].join(' '), c480 === c720 && new Set([c480, c1080, c4K]).size === 3); vrai('et leur touche porte la même', await voyant('1080p') === c1080 && await touche('4K').evaluate(e => getComputedStyle(e).backgroundColor) === c4K)
    await filtre('4K'); await filtre('1080p'); await p.waitForFunction(() => [...document.querySelectorAll('#recents .carte b')].length === 2); vrai('un webm aussi, dont seul l\'écran lit la taille', await noms() === 'fond 1080.webm | garde 1080.mp4'); await filtre('1080p')
    await filtre('À décider'); const libres = await noms(); vrai('« À décider » : ni gardée, ni refusée, ni à refaire', !/garde|refuse|refait/.test(libres) && libres.includes('etoiles 720.mp4') && libres.includes('libre 480.mp4'))
    vrai('vingt-quatre à la fois, « Voir plus » pour la suite', await p.locator('#recents .grille').first().locator('.carte').count() === 24); await p.locator('.plus:visible').first().click(); await p.waitForFunction(() => !liste); await cas('fond 4K.mp4').waitFor(); vrai('« Voir plus » les montre toutes', await p.locator('#recents .grille').first().locator('.carte').count() === 30)
    vrai('le choix vaut aussi pour les images', (await noms()).includes('photo.png'))

    // on juge depuis la liste filtrée : au retour, la prise jugée n'y est plus, le filtre est encore là
    await cas('libre 480.mp4').locator('.carte').click(); await p.waitForFunction(() => cur && document.title === 'libre 480.mp4' && el && !$('attente').textContent); await choix('On garde'); await rentrer()
    vrai('jugée, elle quitte « À décider » ; le filtre reste', !(await noms()).includes('libre 480.mp4') && await touche('À décider').getAttribute('aria-pressed') === 'true')
    // une prise cochée puis cachée par un filtre ne doit pas partir avec les autres
    await cas('etoiles 720.mp4').hover(); await cas('etoiles 720.mp4').locator('.coche').click(); vrai('une prise cochée', await p.locator('#choix:visible').count() === 1); await filtre('480p')
    vrai('cachée par un filtre, elle n\'est plus cochée', await p.evaluate(() => coches.size) === 0 && await p.locator('#choix:visible').count() === 0)
    vrai('rien ne correspond : c\'est dit', (await p.locator('#recents').innerText()).includes('Rien avec ces filtres')); await p.screenshot({ path: travail + '/filtrer_3.png' })
    await p.locator('#filtres').getByRole('button', { name: 'Tout montrer' }).click(); await p.waitForFunction(() => !liste); vrai('« Tout montrer » éteint tout', await p.locator('#filtres [aria-pressed=true]').count() === 0 && await cas('garde 480.mp4').count() === 1 && !await p.locator('#filtres').getByRole('button', { name: 'Tout montrer' }).isVisible())
    // rien de tout cela ne survit à une fermeture : au lancement, tout est là
    await filtre('On garde'); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('à la réouverture, tout se montre', await p.locator('#filtres [aria-pressed=true]').count() === 0 && await cas('refuse 720.mp4').count() === 1)
    await p.evaluate(() => api('/api/settings', { lang: 'en' })); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('en anglais', (await p.locator('#filtres button:visible').allInnerTexts()).join() === 'Keep,Don\'t keep,Redo,To decide,480p,720p,1080p,4K,Best rated')
    vrai('aucune erreur dans la page', !erreurs.length)
    if (rates) throw new Error(rates + ' points à revoir')
  } catch (e) { rates++; console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n') + (erreurs.length ? ' ; page : ' + erreurs.join(' | ') : '')); if (p) await p.screenshot({ path: travail + '/filtrer_echec.png' }).catch(() => {}) }
  await b.close(); srv.kill(); process.exit(rates ? 1 : 0)
})()
