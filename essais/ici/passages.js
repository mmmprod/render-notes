// Ici, sous Linux et sans frais : ce que la 2.1 ajoute, par les vrais boutons et le vrai clavier. In et Out, raccord dans la barre,
// clic droit puis effacer pour de bon, cerclage des rendus traités. Usage : node passages.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', pause = t => new Promise(f => setTimeout(f, t))
const vrai = (q, b) => { if (!b) throw new Error(q); console.log('OK  ' + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 90 secondes'); process.exit(1) }, 9e4).unref()
  fs.rmSync(maison, { recursive: true, force: true }); for (const d of [R, maison + '/Corbeille', maison + '/Ailleurs']) fs.mkdirSync(d, { recursive: true })
  for (const n of ['a noter.mp4', 'juste vue.mp4', 'jamais vue.mp4']) fs.copyFileSync(videos + '/essai une minute.mp4', R + '/' + n)
  fs.copyFileSync(videos + '/essai image.png', R + '/fixe.png'); fs.copyFileSync(videos + '/essai deux, été.mp4', maison + '/Ailleurs/dehors.mp4')
  fs.writeFileSync(R + '/copilote.md', 'le plan 2 part de "juste vue.mp4"')
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R, ANNOTER_PICK: maison + '/Ailleurs/dehors.mp4', ANNOTER_BIN: maison + '/Corbeille' } })
  let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] })
  try {
    for (let i = 0; i < 100 && !url.includes('\n'); i++) await pause(50)
    const p = await b.newPage({ viewport: { width: 1600, height: 860 } }), erreurs = []; p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message))
    const photo = n => p.screenshot({ path: `${travail}/passages_${n}.png` }), toast = () => p.locator('#toast').textContent()
    const carte = n => p.locator('.case', { has: p.locator('.carte b', { hasText: n }) })
    const ouvrir = async n => { await carte(n).locator('.carte').click(); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n); await p.evaluate(() => pose()) }
    const rentrer = async () => { await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor() }
    const va = n => p.evaluate(async n => { aller(n - 1); await pose() }, n), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() })
    const ligne = () => p.evaluate(() => { const r = $('passage').getBoundingClientRect(), t = $('piste').getBoundingClientRect(); return $('passage').hidden ? null : [Math.round((r.left - t.left) / t.width * (pts.length - 1)) + 1, Math.round((r.right - t.left) / t.width * (pts.length - 1)) + 1] })
    const notes = n => fs.readFileSync(`${R}/NOTES_RENDUS/${n}/NOTES.md`, 'utf8'), json = n => JSON.parse(fs.readFileSync(`${R}/NOTES_RENDUS/${n}/notes.json`))
    // tout bouton cliqué doit se voir : ce qu'il joue est relevé, et l'essai le compare aux clics
    await p.addInitScript(() => { window.joues = []; window.cliques = 0; const a = Element.prototype.animate; Element.prototype.animate = function (...q) { joues.push([this.tagName, this.id || this.className]); return a.apply(this, q) }
      addEventListener('click', e => { if (e.target.closest('button')) cliques++ }, true) })
    await p.goto(url.trim()); try {
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()

    // ---- In et Out
    await ouvrir('a noter.mp4')
    vrai('pas de ligne ni de choix tant que rien n\'est posé', await ligne() === null && !await p.locator('#verdict').isVisible())
    await va(100); await p.keyboard.press('i'); await va(160); vrai('après In, la ligne violette suit la lecture', String(await ligne()) === '100,160'); await photo('1_in')
    await va(240); await p.keyboard.press('o'); await va(300); vrai('après Out, elle s\'arrête là', String(await ligne()) === '100,240')
    await p.locator('#verdict').waitFor(); await photo('2_in_out')
    await p.getByRole('button', { name: 'Parfait', exact: true }).click(); await calme()
    let n = json('a noter').notes[0]; vrai('un clic sur Parfait garde le passage', n.frame === 99 && n.end === 239 && n.verdict === 'parfait' && json('a noter').draft === null)
    vrai('la ligne de travail s\'efface, celle du passage reste', await ligne() === null && await p.locator('#reperes .duree.parfait').count() === 1)
    vrai('Claude lit que le passage est parfait', /## Note 1 : image 100, .*jusqu'à l'image 240, .*, passage parfait\n\n\(à garder tel quel\)/.test(notes('a noter')))
    vrai('l\'image du In est gardée', fs.existsSync(R + '/NOTES_RENDUS/a noter/images/N01_F0100_brut.jpg'))
    await p.locator('#in').click(); await va(400); await p.locator('#texte').fill('le bras traverse'); await p.locator('#texte').blur(); await calme()
    vrai('écrire après le In ne le déplace pas', (await ligne())[0] === 300); await p.locator('#out').click(); await p.getByRole('button', { name: 'Pas bon', exact: true }).click(); await calme()
    vrai('la note qui arrive se voit', await p.evaluate(() => joues.some(j => j[0] === 'DIV' && j[1].startsWith('note'))))
    n = json('a noter').notes[1]; vrai('Pas bon, avec son texte', n.frame === 299 && n.end === 399 && n.verdict === 'pas bon' && n.text === 'le bras traverse')
    vrai('Claude lit que le passage n\'est pas bon', /, passage pas bon\n\nle bras traverse/.test(notes('a noter')))
    // en lecture, comme dans un montage
    await va(500); await p.keyboard.press(' '); await pause(400); await p.keyboard.press('i'); await pause(500); vrai('In ne coupe pas la lecture', await p.evaluate(() => playing))
    await p.keyboard.press('o'); await p.evaluate(() => pose()); const [de, a] = await ligne(); vrai('In et Out pendant la lecture : ' + de + ' à ' + a, de > 500 && a > de && !await p.evaluate(() => playing))
    await p.getByRole('button', { name: 'Parfait', exact: true }).click(); await calme(); n = json('a noter').notes[2]
    vrai('l\'image du In est bien prise après coup', n.frame === de - 1 && fs.existsSync(`${R}/NOTES_RENDUS/a noter/images/N03_F${String(de).padStart(4, '0')}_brut.jpg`))
    // se tromper
    await va(700); await p.keyboard.press('i'); await va(650); await p.keyboard.press('o'); vrai('Out avant In : elle le dit', (await toast()).includes('après le In')); await p.locator('#defaire').click(); vrai('on peut enlever le In', await ligne() === null && await p.evaluate(() => cur.doc.draft === null))
    await va(50); await p.keyboard.press('o'); vrai('Out sans In : depuis le début', String(await ligne()) === '1,50'); await calme()
    vrai('un passage en cours se retrouve', json('a noter').draft.end === 49); await rentrer(); await ouvrir('a noter.mp4'); vrai('et sa ligne aussi', String(await ligne()) === '1,50')
    await p.keyboard.press('Control+z'); vrai('Ctrl + Z l\'enlève', await ligne() === null); await calme(); await photo('3_notes')
    vrai('l\'index dit combien de passages sont parfaits', /3 note\(s\), 2 passage\(s\) parfait\(s\)/.test(fs.readFileSync(R + '/NOTES_RENDUS/INDEX.md', 'utf8')))

    // ---- raccord dans la barre du bas
    vrai('le raccord est dans la barre du bas, plus à droite', await p.locator('#cmd #raccord').count() === 1 && await p.locator('#cote #raccord').count() === 0)
    await va(600); await p.locator('#raccord').click(); await p.waitForFunction(() => coupe() && !bascule); vrai('il s\'allume, et In et Out s\'éteignent', await p.locator('#raccord').getAttribute('aria-pressed') === 'true' && await p.locator('#in').isDisabled()); await photo('4_raccord')
    await p.locator('#raccord').click(); vrai('un second clic l\'annule', await p.evaluate(() => !coupe())); await rentrer()
    await ouvrir('fixe.png'); vrai('sur une image fixe : le raccord oui, In et Out non', await p.locator('#raccord').isVisible() && !await p.locator('#in').isVisible()); await rentrer()

    // ---- cerclage
    await ouvrir('juste vue.mp4'); await rentrer(); await p.waitForFunction(() => document.querySelectorAll('.carte.vu').length === 3)
    const classe = n => carte(n).locator('.carte').getAttribute('class')
    vrai('traité, juste vu, jamais vu : trois cerclages', (await classe('a noter')) === 'carte vu fait' && (await classe('juste vue')) === 'carte vu' && (await classe('jamais vue')) === 'carte'); await photo('5_liste')

    // ---- jeter : la question se lit sur l'image, sans sortir de la carte
    const jeter = async n => { await carte(n).hover(); await carte(n).locator('.jeter').click(); await carte(n).locator('.voile .oui').waitFor() }
    const place = n => carte(n).evaluate(c => { const v = c.querySelector('.voile').getBoundingClientRect(), i = c.querySelector('.vue').getBoundingClientRect(), k = c.querySelector('.carte').getBoundingClientRect(), p = c.querySelector('.voile p')
      return [Math.abs(v.left - i.left) < 2 && Math.abs(v.top - i.top) < 2 && Math.abs(v.right - i.right) < 2, v.bottom - i.bottom, v.bottom <= k.bottom, p.scrollHeight <= p.clientHeight + 1] })
    await jeter('juste vue'); let q = await place('juste vue'); vrai('la question couvre l\'image, tient dans la carte et se lit en entier', q[0] && q[1] > -2 && q[2] && q[3]); await photo('6_jeter')
    vrai('elle dit où la prise sert', (await carte('juste vue').locator('.voile').innerText()).includes('copilote.md'))
    await carte('juste vue').locator('.voile p').evaluate(e => { e.textContent = 'Attention : sert dans un_nom_de_copilote_tres_long_2026.md, a des notes, et ailleurs. La copie de l\'app et l\'originale partent ensemble.' })
    q = await place('juste vue'); vrai('un long avertissement reste dans la carte, lisible en entier', q[2] && q[3]); await photo('6_jeter_long')
    await p.keyboard.press('Escape'); vrai('Échap la ferme', await p.locator('.voile').count() === 0)
    const demandes = []; p.on('request', r => { if (r.url().includes('/api/usage')) demandes.push(JSON.parse(r.postData() || '{}').ids) })
    for (const n of ['juste vue', 'jamais vue', 'fixe']) { await carte(n).hover(); await carte(n).locator('.jeter').click() }
    for (const n of ['juste vue', 'jamais vue', 'fixe']) await carte(n).locator('.voile .oui').waitFor()
    vrai('plusieurs questions attendent ensemble', await p.locator('.voile').count() === 3 && demandes.flat().length === 3); await carte('jamais vue').locator('.voile button', { hasText: 'Annuler' }).click()
    vrai('Annuler ne ferme que la sienne', await p.locator('.voile').count() === 2); await carte('juste vue').locator('.voile button', { hasText: 'Annuler' }).click(); await carte('fixe').locator('.voile button', { hasText: 'Annuler' }).click()
    vrai('Annuler ne touche à rien, et rien ne s\'est ouvert', await p.locator('.voile').count() === 0 && fs.existsSync(R + '/fixe.png') && await p.locator('#accueil').isVisible())
    await jeter('juste vue'); await jeter('fixe'); await carte('fixe').locator('.voile .oui').click(); await carte('fixe').waitFor({ state: 'detached' }); vrai('à la Corbeille, et là seulement', !fs.existsSync(R + '/fixe.png') && fs.readdirSync(maison + '/Corbeille').length > 0)
    vrai('la question posée sur l\'autre prise est toujours là', await carte('juste vue').locator('.voile .oui').isVisible()); await carte('juste vue').locator('.voile button', { hasText: 'Annuler' }).click()
    const vider = () => { for (const f of fs.readdirSync(maison + '/Corbeille')) fs.rmSync(maison + '/Corbeille/' + f, { recursive: true }) }; vider()

    // ---- en cocher plusieurs et les jeter d'un coup
    for (let i = 1; i <= 6; i++) fs.copyFileSync(videos + '/essai image.png', `${R}/lot ${i}.png`); fs.writeFileSync(R + '/COPILOTE_x.html', '<img src="lot 3.png">')
    const relire = () => p.evaluate(() => { vus = ''; return lister() }), barre = () => p.locator('#choix p').innerText(), prises = () => p.locator('.case.prise').count(); await relire(); await carte('lot 6').waitFor()
    await carte('lot 1').hover(); await carte('lot 1').locator('.coche').click(); vrai('une coche : la barre arrive', await prises() === 1 && (await barre()).startsWith('1 prise cochée') && await p.locator('#choixOui').innerText() === 'Jeter 1 prise')
    await carte('lot 2').locator('.carte').click(); vrai('ensuite un clic sur l\'image coche, sans rien ouvrir', await prises() === 2 && await p.locator('#accueil').isVisible()); await carte('lot 2').locator('.carte').click(); vrai('un second clic décoche', await prises() === 1)
    const noms = (await p.locator('.case .carte b').allInnerTexts()).filter(n => n.startsWith('lot ')); await p.locator('#choixNon').click(); vrai('Tout décocher', await prises() === 0 && !await p.locator('#choix').isVisible())
    await carte(noms[0]).locator('.carte').click({ modifiers: ['Control'] }); await carte(noms[4]).locator('.carte').click({ modifiers: ['Shift'] }); vrai('Ctrl + clic commence, Maj + clic prend tout entre les deux', await prises() === 5); await photo('6_coches')
    if (!noms.slice(0, 5).includes('lot 3.png')) await carte('lot 3').locator('.carte').click()
    const total = await prises(); demandes.length = 0; await p.locator('#choixOui').click(); await p.locator('.sert').waitFor()
    vrai('une seule recherche pour toutes', demandes.length === 1 && demandes[0].length === total); vrai('celle qui sert est montrée sur son image', await p.locator('.sert').count() === 1 && (await carte('lot 3').locator('.sert').innerText()).includes('COPILOTE_x.html')); await photo('6_sert')
    vrai('rien n\'est parti avant la réponse', fs.readdirSync(maison + '/Corbeille').length === 0); await p.keyboard.press('Escape'); vrai('Échap revient au choix, sans rien décocher', await prises() === total && await p.locator('.sert').count() === 0)
    await p.locator('#choixOui').dblclick(); await p.locator('.sert').waitFor(); await pause(150); const bouge = await p.locator('#choixSauf').boundingBox(); await p.mouse.click(bouge.x + 20, bouge.y + 10); await pause(200); vrai('un double clic trop rapide ne jette rien', fs.readdirSync(maison + '/Corbeille').length === 0)
    await pause(700); await p.locator('#choixSauf').click(); await p.waitForFunction(() => $('toast').textContent.includes('à la Corbeille.')); await p.waitForFunction(() => document.querySelectorAll('.case.prise').length === 1)
    vrai('les autres partent, celle qui sert reste cochée', fs.existsSync(R + '/lot 3.png') && fs.readdirSync(maison + '/Corbeille').length === total - 1 && await toast() === `${total - 1} prises à la Corbeille.`)
    await p.locator('#choixOui').click(); await p.locator('.sert').waitFor(); await pause(800); await p.locator('#choixOui').click(); await carte('lot 3').waitFor({ state: 'detached' }); vrai('et elle aussi si on insiste', !fs.existsSync(R + '/lot 3.png') && !await p.locator('#choix').isVisible())
    const reste = noms.find(n => fs.existsSync(R + '/' + n)); await carte(reste).hover(); await carte(reste).locator('.coche').click(); await p.locator('#choixOui').click(); await carte(reste).waitFor({ state: 'detached' }); vrai('celles qui ne servent pas partent sans question', !fs.existsSync(R + '/' + reste))
    vider(); fs.rmSync(R + '/COPILOTE_x.html')

    // ---- clic droit, effacer
    const clicDroit = async n => { await carte(n).locator('.carte').click({ button: 'right' }); await p.locator('#menu').waitFor() }
    await clicDroit('jamais vue'); await photo('6_menu'); await p.keyboard.press('Escape'); vrai('Échap ferme le menu', !await p.locator('#menu').isVisible())
    await clicDroit('juste vue'); await p.getByRole('menuitem', { name: 'Effacer du disque' }).click(); await p.waitForFunction(() => !$('effacerOui').disabled); await photo('7_avertissement')
    const dit = await p.locator('#effacer').innerText(); vrai('l\'avertissement dit quoi, où elle sert, et que c\'est définitif', dit.includes('juste vue.mp4') && dit.includes('copilote.md') && dit.includes('Corbeille'))
    await p.locator('#effacerNon').click(); vrai('Annuler ne touche à rien', fs.existsSync(R + '/juste vue.mp4'))
    await clicDroit('jamais vue'); await p.locator('#menuEffacer').click(); await p.waitForFunction(() => !$('effacerOui').disabled); await p.keyboard.press('Enter'); await pause(300); vrai('Entrée n\'efface pas par mégarde', fs.existsSync(R + '/jamais vue.mp4'))
    if (await p.locator('#effacer').isVisible()) await p.locator('#effacerNon').click()
    await clicDroit('jamais vue'); await p.locator('#menuEffacer').click(); await p.locator('#effacerOui').click(); await p.waitForFunction(() => !$('toast').hidden && $('toast').textContent.startsWith('Effacé'))
    vrai('effacée du disque, pas dans la Corbeille', !fs.existsSync(R + '/jamais vue.mp4') && fs.readdirSync(maison + '/Corbeille').length === 0); await carte('jamais vue').waitFor({ state: 'detached' })
    await clicDroit('a noter'); await p.locator('#menuEffacer').click(); await p.waitForFunction(() => !$('effacerOui').disabled); vrai('elle prévient que la prise a des notes, et qu\'elles restent', (await p.locator('#effacer').innerText()).includes('Tes notes, elles, restent')); await p.locator('#effacerOui').click(); await carte('a noter').waitFor({ state: 'detached' })
    vrai('la prise est partie, ses notes sont là', !fs.existsSync(R + '/a noter.mp4') && json('a noter').notes.length === 3)
    // une vidéo chargée du dehors : la copie de l'app part, et rien d'autre
    await p.locator('#ouvrir').click(); await p.waitForFunction(() => cur && !$('attente').textContent); await rentrer(); await clicDroit('dehors'); await p.locator('#menuEffacer').click(); await p.locator('#effacerOui').click(); await carte('dehors').waitFor({ state: 'detached' })
    vrai('l\'originale hors des dossiers donnés n\'est pas touchée', fs.existsSync(maison + '/Ailleurs/dehors.mp4') && !fs.existsSync(R + '/NOTES_RENDUS/dehors/dehors.mp4'))
    // ---- chaque bouton répond au clic
    const j = await p.evaluate(() => [joues.filter(j => j[0] === 'BUTTON').length, cliques]); vrai('chaque clic sur un bouton s\'est vu : ' + j[0] + ' sur ' + j[1], j[0] === j[1] && j[1] > 20)
    await p.locator('#versReglages').hover(); await p.mouse.down(); vrai('un bouton tenu reste enfoncé', await p.locator('#versReglages').evaluate(e => getComputedStyle(e).translate) === '0px 2px'); await p.mouse.up()
    await pause(60); await photo('8_bouton')
    vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
    } catch (e) { try { await photo('echec') } catch { } ; throw new Error(e.message + ' ; erreurs de page : ' + erreurs.join(' | ')) } } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
