// Ici, sous Linux et sans frais : l'app s'ouvre en anglais, sans un mot de français sur aucun écran ni dans NOTES.md, et passe au français par son bouton.
// Usage : node langue.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Takes', pause = t => new Promise(f => setTimeout(f, t))
const vrai = (q, b) => { if (!b) throw new Error(q); console.log('OK  ' + q) }
// Des noms de fichiers sans accent ni mot français : tout ce qui en a vient de l'app.
const FRANCAIS = /[éèêëàâçùûôîœ«»]|\b(le|la|les|un|une|des|du|de|et|ou|est|pas|tes|ton|ce|cette|dans|sur|sous|avec|pour|plus|tout|tous|note entier|jeter|lire|voir|fermer|retirer|changer|annuler|dossier|plan|soucis|rendu|rendus|prise|prises|octets|introuvable)\b|\d (mo|go)\b/i

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 90 secondes'); process.exit(1) }, 9e4).unref()
  fs.rmSync(maison, { recursive: true, force: true }); for (const d of [R + '/run', maison + '/Bin']) fs.mkdirSync(d, { recursive: true })
  fs.copyFileSync(videos + '/essai une minute.mp4', R + '/one.mp4'); fs.copyFileSync(videos + '/essai deux, été.mp4', R + '/two.mp4')
  for (const n of ['still', 'used', 'spare', 'other']) fs.copyFileSync(videos + '/essai image.png', R + '/' + n + '.png'); for (let i = 1; i < 25; i++) fs.copyFileSync(videos + '/essai image.png', R + '/run/f' + i + '.png')
  fs.writeFileSync(R + '/COPILOTE.html', '<img src="used.png">'); fs.writeFileSync(R + '/text.md', 'run/f3.png')
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }); let srv, p, erreurs = []
  const lancer = async () => { srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_LANGUE: '', ANNOTER_DONNES: R, ANNOTER_FOLDER: R, ANNOTER_BIN: maison + '/Bin' } }); let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
    for (let i = 0; i < 100 && !url.includes('\n'); i++) await pause(50)
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(url.trim()) }
  try {
    await lancer(); let tous = 0
    const lus = () => p.evaluate(() => { const l = [], w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT); while (w.nextNode()) { const e = w.currentNode.parentElement; if (e.tagName !== 'SCRIPT' && e.closest('[lang=fr]') !== e && e.offsetParent !== undefined && w.currentNode.data.trim()) l.push(w.currentNode.data.trim()) }
      for (const e of document.querySelectorAll('*')) for (const a of ['title', 'placeholder', 'aria-label', 'alt']) if (e.getAttribute(a)) l.push(e.getAttribute(a)); l.push(document.title); return [...new Set(l)] })
    const ecran = async nom => { const l = (await lus()).filter(x => !x.startsWith('Language / ')), f = l.filter(x => FRANCAIS.test(x.replace(/\S*(\/|\\)\S*/g, ''))); tous += l.length; await p.screenshot({ path: `${travail}/langue_${nom}.png` }); vrai(nom + ' : ' + l.length + ' textes, tout en anglais' + (f.length ? ' SAUF ' + JSON.stringify(f) : ''), !f.length) }
    const carte = n => p.locator('.case', { has: p.locator('.carte b', { hasText: n }) }), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() }), va = n => p.evaluate(async n => { aller(n - 1); await pose() }, n)
    const ouvrir = async n => { await carte(n).locator('.carte').click(); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n); await p.evaluate(() => pose()) }, rentrer = async () => { await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor() }
    await ecran('1_premier'); vrai('anglais par défaut', await p.evaluate(() => document.documentElement.lang) === 'en')
    await p.getByRole('button', { name: 'Choose my folder' }).click(); await carte('still').waitFor(); await ecran('2_liste')
    await ouvrir('one.mp4'); await va(100); await p.keyboard.press('i'); await va(200); await p.keyboard.press('o'); await ecran('3_passage'); await p.getByRole('button', { name: 'Perfect', exact: true }).click(); await calme()
    await va(300); await p.locator('#raccord').click(); await p.waitForFunction(() => coupe() && !bascule); await va(400); await p.locator('#soucis button', { hasText: 'Lighting' }).click(); await p.locator('#soucis button', { hasText: 'Eyeline' }).click(); await p.locator('#texte').fill('darker here'); await ecran('4_raccord'); await p.locator('#ajouter').click(); await calme()
    await va(500); const s = await p.locator('#scene').boundingBox(); for (const [x, y] of [[.5, .5]]) await p.mouse.click(s.x + s.width * x, s.y + s.height * y); await p.locator('#texte').fill('the hand'); await p.locator('#ajouter').click(); await calme()
    await p.locator('.critere[data-k=jeu] button').nth(3).click(); await p.locator('#genre').selectOption({ label: 'Live action' }); await calme(); await va(600); await p.mouse.click(s.x + s.width * .4, s.y + s.height * .4); await calme(); await ecran('5_notes')
    const D = R + '/NOTES_RENDUS/one', md = fs.readFileSync(D + '/NOTES.md', 'utf8'), doc = JSON.parse(fs.readFileSync(D + '/notes.json')); fs.copyFileSync(D + '/NOTES.md', travail + '/NOTES_en.md'); fs.copyFileSync(R + '/NOTES_RENDUS/INDEX.md', travail + '/INDEX_en.md')
    const restes = md.split('\n').concat(fs.readFileSync(R + '/NOTES_RENDUS/INDEX.md', 'utf8').split('\n')).filter(x => FRANCAIS.test(x.replace(/\S*(\/|\\)\S*/g, ''))); vrai('NOTES.md et INDEX.md en anglais' + (restes.length ? ' SAUF ' + JSON.stringify(restes) : ''), !restes.length && md.includes(', perfect section') && md.includes("What's off, ticked: Eyeline, Lighting.") && md.includes('style: Live action') && md.includes('- Acting: 4 out of 5'))
    vrai('notes.json ne change pas de mots avec la langue', doc.notes[0].verdict === 'parfait' && doc.notes[1].cut.kinds.join() === 'Regard,Lumière' && doc.grade.style === 'Prise de vue réelle')
    await rentrer(); await carte('used').hover(); await carte('used').locator('.jeter').click(); await carte('used').locator('.voile .oui').waitFor(); await ecran('6_jeter'); await p.keyboard.press('Escape')
    for (const n of ['used', 'spare', 'other']) { await carte(n).hover(); await carte(n).locator('.coche').click() } await ecran('7_coches'); await p.locator('#choixOui').click(); await p.locator('.sert').waitFor(); await ecran('8_sert'); await p.keyboard.press('Escape'); await p.keyboard.press('Escape')
    await carte('still').locator('.carte').click({ button: 'right' }); await p.locator('#menu button').click(); await p.waitForFunction(() => !$('effacerOui').disabled); await ecran('9_effacer'); await p.locator('#effacerNon').click()
    await p.locator('#versMenage').click(); await p.locator('.lot').first().waitFor(); await ecran('10_menage'); await p.locator('.lot button', { hasText: 'View' }).first().click(); await p.locator('#planche button').first().click(); await ecran('11_dossier'); await p.locator('#finMenage').click()
    const refus = await p.evaluate(async () => { const l = []; for (const [u, q] of [['/api/rien'], ['/api/usage?id=zz'], ['/api/throw', { ids: ['zz'] }], ['/api/open', { path: '/x.txt' }], ['/api/open', { path: '/absent.mp4' }], ['/api/settings', { places: ['/absent'] }], ['/api/settings', { notes: '/absent' }], ['/api/index?id=zz'], ['/api/save?id=zz', {}]]) await api(u, q).then(() => l.push('passé : ' + u), e => l.push(e.message)); return l })
    vrai('les refus aussi : ' + refus.join(' | '), !refus.some(x => FRANCAIS.test(x) || x.startsWith('passé')))
    await p.locator('#versReglages').click(); await p.locator('#reglages[open]').waitFor(); await pause(400); await ecran('12_reglages')
    // ---- le bouton
    await p.getByRole('button', { name: 'Français' }).click(); await p.waitForFunction(() => document.documentElement.lang === 'fr' && document.querySelector('.carte')); vrai('Français, d\'un clic', await p.locator('#versReglages').innerText() === 'Réglages' && await p.locator('#question').innerText() === 'Quel rendu on regarde ?'); await p.screenshot({ path: travail + '/langue_13_francais.png' })
    await ouvrir('one.mp4'); vrai('les notes écrites en anglais se lisent en français', (await p.locator('#liste').innerText()).toLowerCase().includes('raccord : regard, lumière') && await p.locator('#genre').inputValue() === 'Prise de vue réelle'); await rentrer()
    await p.close(); srv.kill(); await pause(200); await lancer(); await p.locator('.carte').first().waitFor(); vrai('au lancement suivant, le français est resté', await p.locator('#versReglages').innerText() === 'Réglages')
    await p.locator('#versReglages').click(); await p.getByRole('button', { name: 'English' }).click(); await p.waitForFunction(() => document.documentElement.lang === 'en' && document.querySelector('.carte')); vrai('et retour à l\'anglais', await p.locator('#versReglages').innerText() === 'Settings')
    vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
  } catch (e) { try { await p.screenshot({ path: travail + '/langue_echec.png' }) } catch { } ; throw new Error(e.message + ' ; erreurs de page : ' + erreurs.join(' | ')) } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
