// Ici, sous Linux et sans frais : clic droit, copier la note d'un rendu, la coller sur un autre, sans jamais rien écraser sans demander.
// Usage : node coller.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', N = R + '/NOTES_RENDUS', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }
const md = n => fs.readFileSync(N + '/' + n + '/NOTES.md', 'utf8'), json = n => JSON.parse(fs.readFileSync(N + '/' + n + '/notes.json', 'utf8')), la = n => fs.existsSync(N + '/' + n)

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 90 secondes'); process.exit(1) }, 9e4).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  ;['modele', 'vierge', 'deja', 'autre'].forEach((n, i) => { fs.copyFileSync(videos + '/' + (i % 2 ? 'essai deux, été.mp4' : 'essai une minute.mp4'), R + '/' + n + '.mp4'); fs.utimesSync(R + '/' + n + '.mp4', 1.79e9 - i * 60, 1.79e9 - i * 60) })
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0]); await p.evaluate(() => api('/api/settings', { same: false })) /* ses vidéos sont des copies d'une même : meme.js s'occupe de la reprise */
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    const cas = n => p.locator('.case', { has: p.locator('.carte b', { hasText: n }) }), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() })
    const ouvrir = async n => { await cas(n).locator('.carte').click(); await p.waitForFunction(n => cur && document.title.startsWith(n) && el && !$('attente').textContent, n) }
    const rentrer = async () => { await calme(); await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor(); await p.waitForFunction(() => !liste) }
    const droit = async n => { await cas(n).locator('.carte').click({ button: 'right' }); await p.locator('#menu').waitFor(); return (await p.locator('#menu button:visible').allInnerTexts()).join(' | ') }
    const avis = async n => (await cas(n).locator('.avis').count()) ? (await cas(n).locator('.avis').innerText()).replace(/\s+/g, ' ').trim() : ''
    const toast = t => p.waitForFunction(t => !$('toast').hidden && $('toast').textContent.includes(t), t), menu = t => p.locator('#menu').getByRole('menuitem', { name: t }).click()
    const etoile = (k, n) => p.locator(`.critere[data-k=${k}] button`).nth(n - 1).click(), choix = t => p.locator('#decision').getByRole('button', { name: t, exact: true }).click()

    vrai('rien à copier ni à coller : le menu reste celui d\'avant', await droit('vierge') === 'Effacer du disque'); await p.keyboard.press('Escape')
    await ouvrir('modele'); await etoile('lumiere', 4); await etoile('jeu', 3); await choix('On garde'); await p.locator('#raison').fill('la lumière est exactement celle que je veux')
    await p.locator('#texte').fill('sa main traverse la rampe'); await p.locator('#ajouter').click(); await rentrer()
    await ouvrir('deja'); await etoile('physique', 1); await choix('On garde pas'); await p.locator('#raison').fill('elle vole'); await p.locator('#texte').fill('ici elle vole'); await p.locator('#ajouter').click(); await rentrer()
    const avantModele = md('modele'), avantDeja = JSON.stringify(json('deja'))

    const m1 = await droit('modele'); vrai('sur un rendu noté, « Copier la note » : ' + m1, m1 === 'Copier la note | Effacer du disque'); await p.screenshot({ path: travail + '/coller_1.png' })
    if (rates) throw new Error('le menu n\'a pas « Copier la note »')
    await menu('Copier la note'); await toast('Note copiée'); vrai('elle dit ce qui ne se copie pas', (await p.locator('#toast').innerText()).includes('posées'))
    const m2 = await droit('vierge'); vrai('sur un autre, « Coller » dit de qui : ' + m2, m2 === 'Coller la note de modele.mp4 | Effacer du disque'); await p.screenshot({ path: travail + '/coller_2.png' })
    await menu('Coller la note'); await toast('Note collée'); await p.waitForFunction(() => !liste); await cas('vierge').locator('.avis').waitFor()
    vrai('la vignette montre la note collée', await avis('vierge') === 'Gardé ★ 3,5')
    const v = json('vierge'); vrai('étoiles, choix et raison y sont', v.grade.stars.lumiere === 4 && v.grade.stars.jeu === 3 && v.grade.decision === 'garde' && v.grade.why === 'la lumière est exactement celle que je veux')
    vrai('la note posée sur une image du modèle n\'est pas venue', v.notes.length === 0 && !md('vierge').includes('rampe'))
    vrai('Claude lit d\'où elle vient', v.grade.from === 'modele.mp4' && md('vierge').includes('- Note copiée de modele.mp4 : ')); vrai('et dans l\'index', /note copiée de modele\.mp4, vierge/.test(fs.readFileSync(N + '/INDEX.md', 'utf8')))
    vrai('le modèle n\'a pas changé', md('modele') === avantModele)
    vrai('pas de « Coller » sur le modèle lui-même', await droit('modele') === 'Copier la note | Effacer du disque'); await p.keyboard.press('Escape')

    await droit('deja'); await menu('Coller la note'); await p.locator('#coller[open]').waitFor(); const q = await p.locator('#coller').innerText(); await p.screenshot({ path: travail + '/coller_3.png' })
    vrai('déjà noté : elle demande, et montre les deux', q.includes('deja.mp4') && q.includes('Pas gardé ★ 1') && q.includes('Gardé ★ 3,5')); await p.locator('#collerNon').click()
    vrai('Annuler : rien n\'a bougé', JSON.stringify(json('deja')) === avantDeja && await avis('deja') === 'Pas gardé ★ 1')
    await droit('deja'); await menu('Coller la note'); await p.locator('#coller[open]').waitFor(); await p.keyboard.press('Escape'); vrai('Échap : rien n\'a bougé', !await p.locator('#coller[open]').count() && JSON.stringify(json('deja')) === avantDeja)
    await droit('deja'); await menu('Coller la note'); await p.locator('#collerOui').click(); await cas('deja').locator('.avis', { hasText: 'Gardé ★ 3,5' }).waitFor(); const d = json('deja')
    vrai('Remplacer : la note est là, ses notes sur les images aussi', d.grade.decision === 'garde' && !d.grade.stars.physique && d.notes.length === 1 && d.notes[0].text === 'ici elle vole' && md('deja').includes('ici elle vole'))

    // jugé pour de bon ensuite : ce n'est plus une copie
    await ouvrir('vierge'); vrai('ouvert, la note collée est à l\'écran', (await p.locator('#globale').innerText()).includes('3,5') && await p.locator('#raison').inputValue() === 'la lumière est exactement celle que je veux')
    await etoile('jeu', 5); await rentrer(); vrai('retouchée à la main, elle n\'est plus dite copiée', json('vierge').grade.from === undefined && !md('vierge').includes('Note copiée') && json('vierge').grade.stars.lumiere === 4)
    // copie d'une copie : c'est toujours le premier rendu qui est nommé ; la copie ne suit pas ce que devient le modèle
    await droit('deja'); await menu('Copier la note'); await toast('Note copiée'); fs.rmSync(R + '/deja.mp4'); await droit('autre'); await menu('Coller la note'); await p.waitForFunction(() => $('toast').textContent.includes('autre.mp4'))
    vrai('copie d\'une copie : le premier rendu est nommé, même si le modèle est parti', json('autre').grade.from === 'modele.mp4')
    await p.evaluate(() => api('/api/settings', { lang: 'en' })); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('en anglais : ' + await droit('modele'), (await p.locator('#menu button:visible').allInnerTexts()).join() === 'Copy rating,Delete from disk')
    await menu('Copy rating'); await toast('Rating copied'); await droit('vierge'); await menu('Paste rating'); await p.locator('#coller[open]').waitFor(); const en = await p.locator('#coller').innerText(); await p.locator('#collerOui').click(); await toast('Rating pasted'); vrai('la question et NOTES.md aussi', !/déjà|remplac|Annuler/i.test(en) && md('vierge').includes('- Rating copied from modele.mp4: '))
    vrai('aucune erreur dans la page', !erreurs.length)
    if (rates) throw new Error(rates + ' points à revoir')
  } catch (e) { rates++; console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n') + (erreurs.length ? ' ; page : ' + erreurs.join(' | ') : '')); if (p) await p.screenshot({ path: travail + '/coller_echec.png' }).catch(() => {}) }
  await b.close(); srv.kill(); process.exit(rates ? 1 : 0)
})()
