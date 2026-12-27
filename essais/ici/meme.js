// Ici, sous Linux et sans frais : la même prise en 480p, 1080p… reprend toute seule la note donnée à l'une ; une autre sortie du même texte, jamais.
// Usage : node meme.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn, execFileSync } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', N = R + '/NOTES_RENDUS', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }
const la = n => fs.existsSync(N + '/' + n + '/notes.json'), brut = n => la(n) ? fs.readFileSync(N + '/' + n + '/notes.json', 'utf8') : '', json = n => JSON.parse(brut(n)), md = n => fs.readFileSync(N + '/' + n + '/NOTES.md', 'utf8')

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 110 secondes'); process.exit(1) }, 1.1e5).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  let age = 0; const poser = (n, taille, source, crf = 26, filtre = '') => { const f = R + '/' + n + '.mp4'
    execFileSync('ffmpeg', ['-y', '-v', 'error', '-f', 'lavfi', '-i', source, '-vf', filtre + 'scale=' + taille, '-t', '4', '-pix_fmt', 'yuv420p', '-c:v', 'libx264', '-preset', 'ultrafast', '-crf', crf + '', f]); age++; fs.utimesSync(f, 1.79e9 - age * 60, 1.79e9 - age * 60) }
  // un plan qui bouge, sa sortie en 1080p, la même retouchée dans un coin, une autre sortie du même texte, et une prise sans rapport de même durée
  const plan = 'mandelbrot=s=960x540:r=24:start_scale=2:end_scale=0.4:end_pts=96', retouche = "drawbox=x=760:y=60:w=110:h=90:color=gray@0.6:t=fill:enable='gt(t,1)',"
  poser('plan 480', '848:480', plan, 30); poser('plan 1080', '1920:1080', plan, 20); poser('retouche', '848:480', plan, 26, retouche); poser('retouche bis', '1280:720', plan, 26, retouche)
  poser('autre sortie', '848:480', 'mandelbrot=s=960x540:r=24:start_scale=2:end_scale=0.4:end_pts=96:start_x=-0.35:start_y=-0.35', 26); poser('sans rapport', '848:480', 'testsrc2=s=960x540:r=24', 26)
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(9000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0])
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    const cas = n => p.locator('.case', { has: p.locator('.carte b', { hasText: new RegExp('^' + n + '\\.mp4$') }) })
    const fini = () => p.waitForFunction(() => typeof jumelle === 'undefined' || !jumelle && !liste, null, { timeout: 40000 })
    const ouvrir = async n => { await cas(n).locator('.carte').click(); await p.waitForFunction(n => cur && document.title.startsWith(n) && el && !$('attente').textContent, n) }
    const rentrer = async () => { await p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() }); await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor(); await pause(100); await fini() }
    const avis = async n => (await cas(n).locator('.avis').count()) ? (await cas(n).locator('.avis').innerText()).replace(/\s+/g, ' ').trim() : '', texte = async n => (await cas(n).innerText()).replace(/\s+/g, ' ')
    const etoile = (k, n) => p.locator(`.critere[data-k=${k}] button`).nth(n - 1).click(), choix = t => p.locator('#decision').getByRole('button', { name: t, exact: true }).click()

    await ouvrir('plan 480'); await etoile('lumiere', 4); await etoile('jeu', 3); await choix('On garde'); await p.locator('#raison').fill('la bonne'); await p.locator('#texte').fill('ici, la main'); await p.locator('#ajouter').click(); await rentrer()
    vrai('la même prise en 1080p a repris la note : ' + await avis('plan 1080'), await avis('plan 1080') === 'Gardé ★ 3,5'); await p.screenshot({ path: travail + '/meme_1.png' })
    if (rates) throw new Error('rien n\'est repris')
    const s = json('plan 1080'); vrai('étoiles, choix et raison y sont, et d\'où ils viennent', s.grade.stars.lumiere === 4 && s.grade.decision === 'garde' && s.grade.why === 'la bonne' && s.grade.from === 'plan 480.mp4')
    vrai('sa vignette le dit : ' + await texte('plan 1080'), (await texte('plan 1080')).includes('Note reprise de plan 480.mp4')); vrai('Claude aussi le lit', md('plan 1080').includes('Note copiée de plan 480.mp4'))
    vrai('les notes posées sur une image ne suivent pas', s.notes.length === 0)
    vrai('une autre sortie du même texte n\'a rien reçu, une prise sans rapport non plus', !la('autre sortie') && !la('sans rapport') && !(await texte('autre sortie')).includes('Même'))
    vrai('dans le doute, elle propose et n\'écrit rien', !la('retouche') && /Même plan que plan (480|1080)\.mp4 \?/.test(await texte('retouche'))); await p.screenshot({ path: travail + '/meme_2.png' })
    await cas('retouche').getByRole('button', { name: 'Non', exact: true }).click(); await p.waitForFunction(() => !liste); await pause(200); await fini()
    vrai('« Non » : la question s\'en va', !(await texte('retouche')).includes('Même plan') && !la('retouche'))
    await cas('retouche bis').getByRole('button', { name: 'Oui', exact: true }).click(); await cas('retouche bis').locator('.avis').waitFor(); vrai('« Oui » : la note est reprise', await avis('retouche bis') === 'Gardé ★ 3,5')
    await p.reload(); await p.locator('.carte').first().waitFor(); await pause(300); await fini(); vrai('rouverte, elle ne repose pas la question', !(await texte('retouche')).includes('Même plan'))

    await ouvrir('plan 480'); await etoile('lumiere', 5); await etoile('jeu', 5); await rentrer()
    vrai('la note de départ change, la reprise suit', await avis('plan 1080') === 'Gardé ★ 5')
    await ouvrir('plan 1080'); vrai('ouverte, elle dit d\'où vient sa note', (await p.locator('#reprise').innerText()).includes('plan 480.mp4')); await p.screenshot({ path: travail + '/meme_3.png' })
    await etoile('physique', 1); vrai('une étoile touchée : c\'est la sienne', !await p.locator('#reprise').isVisible()); await rentrer(); const sienne = brut('plan 1080'); vrai('et ce n\'est plus dit repris', json('plan 1080').grade.from === undefined && !(await texte('plan 1080')).includes('reprise'))
    const depart = brut('plan 480'); await ouvrir('plan 480'); await etoile('lumiere', 2); await rentrer(); vrai('jugée à part, elle ne bouge plus jamais', brut('plan 1080') === sienne); vrai('et n\'écrase pas l\'autre', json('plan 480').grade.stars.physique === undefined && brut('plan 480') !== depart)

    // vidée à la main : elle reste vide
    await ouvrir('retouche bis'); for (const k of ['lumiere', 'jeu', 'physique']) for (const x of await p.locator(`.critere[data-k=${k}] button[aria-pressed=true]`).all()) await x.click(); await choix('On garde'); await p.locator('#raison').fill(''); await rentrer()
    vrai('vidée à la main, elle ne se remplit pas toute seule : ' + await avis('retouche bis'), await avis('retouche bis') === '' && !(await texte('retouche bis')).includes('Même plan'))

    // arrivée plus tard, et réglage éteint
    await p.evaluate(() => api('/api/settings', { same: false })); poser('plan 720', '1280:720', plan, 24); await p.evaluate(() => { vus = ''; return lister() }); await pause(500); await fini(); vrai('réglage éteint : rien ne se reprend', !la('plan 720'))
    await p.locator('#versReglages').click(); await p.locator('#memes').waitFor(); vrai('le réglage est éteint à l\'écran', await p.locator('#memes').getAttribute('aria-pressed') === 'false'); await p.locator('#memes').click(); await p.locator('#finReglages').click()
    await cas('plan 720').locator('.avis').waitFor({ timeout: 20000 }); await fini(); vrai('rallumé : la nouvelle prise prend la note la plus récente : ' + json('plan 720').grade.from, json('plan 720').grade.from === 'plan 480.mp4')
    await p.evaluate(() => api('/api/settings', { lang: 'en' })); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('en anglais aussi', (await texte('plan 720')).includes('Rating carried over from plan 480.mp4'))
    vrai('aucune erreur dans la page : ' + erreurs.join(' ; '), !erreurs.length)
  } catch (e) { rates++; console.log('NON ' + e.message.split('\n').slice(0, 6).join('\n')); await p?.screenshot({ path: travail + '/meme_rate.png' }) }
  await b.close(); srv.kill(); console.log(rates ? `RATÉ : ${rates} points à revoir` : 'Tout est bon.'); process.exit(rates ? 1 : 0)
})()
