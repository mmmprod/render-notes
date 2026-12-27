// Ici, sous Linux et sans frais : « Meilleures notes » classe l'accueil par un critère ou par la note globale, avec les filtres, sans rien changer aux notes.
// Usage : node classer.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 90 secondes'); process.exit(1) }, 9e4).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  // dans l'ordre du temps, de la plus récente à la plus ancienne ; la meilleure en jeu est la plus vieille, derrière « Voir plus »
  const l = { 'a.mp4': { jeu: 3, prompt: 5, lumiere: 1 }, 'b.mp4': { jeu: 4 }, 'c.mp4': { prompt: 4, lumiere: 5 }, 'd.mp4': { comedien: 1, objets: 3 }, 'e.mp4': { jeu: 4, lumiere: 5 }, 'f.png': { lumiere: 2 }, 'g.png': { lumiere: 4 } }, poser = (n, i) => { const f = R + '/' + n; fs.copyFileSync(videos + (n.endsWith('png') ? '/essai image.png' : '/essai deux, été.mp4'), f); fs.appendFileSync(f, Buffer.alloc(8 + i)); fs.utimesSync(f, 1.79e9 - i * 60, 1.79e9 - i * 60) }
  Object.keys(l).forEach(poser); for (let i = 0; i < 26; i++) poser('z' + String(i).padStart(2, '0') + '.mp4', 20 + i); poser('vieille.mp4', 99); l['vieille.mp4'] = { jeu: 5, lumiere: 1 }
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R, ANNOTER_BIN: maison + '/Corbeille' } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0]); await p.evaluate(() => api('/api/settings', { same: false })) /* ses vidéos sont des copies d'une même : meme.js s'occupe de la reprise */
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    const bouton = p.locator('#meilleures'), menu = p.locator('#criteres'), quoi = t => menu.getByRole('menuitemcheckbox', { name: t, exact: true }), fini = () => p.waitForFunction(() => !liste)
    const classer = async t => { await bouton.click(); for (const c of await menu.locator('[aria-checked=true]').all()) if ((await c.innerText()).trim() !== t) await c.click(); await quoi(t).click(); vrai('le menu reste ouvert pour en cocher d\'autres', await menu.isVisible()); await bouton.click(); await fini(); await pause(350) }, // le halo du clic, 320 ms, agite le bouton : Playwright défilerait en insistant
      grille = i => p.locator('#recents .grille').nth(i), noms = async i => (await grille(i).locator('.carte b').allInnerTexts()).map(n => n.split('.')[0]).join(' ')
    const avis = n => p.locator('.case', { has: p.locator('.carte b', { hasText: new RegExp('^' + n + '(.mp4)?$') }) }).locator('.avis').innerText()
    vrai('le bouton est là', await bouton.isVisible() && (await bouton.innerText()).trim() === 'Meilleures notes'); if (rates) throw new Error('pas de bouton')
    for (const [n, e] of Object.entries(l)) { if (!Object.keys(e).length) continue; await p.evaluate(f => ouvrir({ path: f }), R + '/' + n); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n)
      for (const [k, v] of Object.entries(e)) await p.locator(`.critere[data-k=${k}] button`).nth(v - 1).click()
      if (n === 'b.mp4') await p.locator('#decision').getByRole('button', { name: 'On garde', exact: true }).click()
      await p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() }); await p.locator('#retour').click(); await p.locator('#accueil:visible').waitFor(); await fini() }
    const depart = await noms(0), ecrits = () => fs.readdirSync(R + '/NOTES_RENDUS', { recursive: true }).filter(f => /notes\.json|NOTES\.md$/.test(f)).sort().map(f => fs.readFileSync(R + '/NOTES_RENDUS/' + f, 'utf8')).join(), avant = ecrits()

    await bouton.click(); vrai('onze façons de classer', (await menu.locator('button').allInnerTexts()).map(t => t.trim()).join() === 'Note globale,Fidèle à ma demande,Lumière,Qualité graphique,Rendu du décor,Fidélité objets et décor,Mise en scène,Jeu d\'acteur,Fidélité du comédien,Cohérence et logique,Physique'); await p.screenshot({ path: travail + '/classer_1.png' })
    await p.keyboard.press('Escape'); vrai('Échap ferme le menu, rien n\'est classé', !await menu.isVisible() && await noms(0) === depart)
    await classer('Jeu d\'acteur'); vrai('jeu d\'acteur : la meilleure d\'abord, même très ancienne ; à égalité, la mieux notée en tout : ' + await noms(0), await noms(0) === 'vieille e b a'); await p.screenshot({ path: travail + '/classer_2.png' })
    vrai('l\'étoile de la vignette est celle du critère', await avis('vieille') === '★ 5' && await avis('b.mp4') === 'Gardé ★ 4' && await avis('a.mp4') === '★ 3')
    vrai('le titre et le bouton disent le critère', (await p.locator('.pli').first().innerText()).replace(/\s+/g, '') === 'Meilleuresvidéos,jeud\'acteur4sur32' && (await bouton.innerText()).trim() === 'Jeu d\'acteur' && await bouton.getAttribute('aria-pressed') === 'true')
    vrai('aucune image notée en jeu : pas de rang d\'images', await p.locator('#recents .grille').count() === 1)
    await classer('Lumière'); vrai('lumière, vidéos et images : ' + await noms(0) + ' / ' + await noms(1), await noms(0) === 'c e a vieille'); vrai('images classées aussi', await noms(1) === 'g f')
    // plusieurs à la fois : la moyenne de ceux qui sont notés ; à égalité, celle qui l'est sur le plus d'entre eux
    await bouton.click(); await quoi('Jeu d\'acteur').click(); await p.screenshot({ path: travail + '/classer_3.png' }); vrai('lumière et jeu : ' + await noms(0), await noms(0) === 'c e b vieille a' && await avis('e.mp4') === '★ 4,5' && await avis('c.mp4') === '★ 5' && await avis('a.mp4') === '★ 2')
    vrai('le bouton et le titre disent les deux', (await bouton.innerText()).trim() === 'Lumière + Jeu d\'acteur' && (await p.locator('.pli').first().innerText()).includes('lumière + jeu d\'acteur'))
    await quoi('Physique').click(); vrai('trois : le bouton les compte', (await bouton.innerText()).trim() === '3 critères'); await quoi('Note globale').click(); vrai('la note globale va seule', await menu.locator('[aria-checked=true]').count() === 1 && await noms(0) === 'c e b a vieille d')
    await quoi('Lumière').click(); vrai('un critère la remplace', await noms(0) === 'c e a vieille'); await bouton.click()
    await classer('Fidèle à ma demande'); vrai('fidèle à ma demande', await noms(0) === 'a c')
    await classer('Fidélité du comédien'); vrai('fidélité du comédien, l\'ancienne note n\'en a pas', await noms(0) === 'd')
    await classer('Note globale'); vrai('note globale : ' + await noms(0), await noms(0) === 'c e b a vieille d' && await avis('c.mp4') === '★ 4,5')
    await p.locator('#filtres').getByRole('button', { name: 'On garde', exact: true }).click(); await fini(); vrai('avec un filtre : la meilleure des gardées', await noms(0) === 'b')
    await p.locator('#filtres').getByRole('button', { name: 'On garde', exact: true }).click(); await fini()
    await classer('Physique'); vrai('rien de noté : c\'est dit', (await p.locator('#recents').innerText()).includes('Rien de noté'))
    await classer('Physique'); vrai('le même critère, recliqué, rend la liste d\'avant', await noms(0) === depart && await bouton.getAttribute('aria-pressed') === 'false' && (await bouton.innerText()).trim() === 'Meilleures notes')
    // on corrige une note depuis le classement : au retour, le rang suit
    await classer('Jeu d\'acteur'); await p.locator('.case', { has: p.locator('.carte b', { hasText: 'a.mp4' }) }).locator('.carte').click(); await p.waitForFunction(() => cur && document.title === 'a.mp4' && el && !$('attente').textContent); vrai('classer n\'a rien changé aux notes', ecrits() === avant)
    await p.locator('.critere[data-k=jeu] button').nth(4).click(); await p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() }); await p.locator('#retour').click(); await p.locator('#accueil:visible').waitFor(); await fini(); vrai('une étoile de plus, et elle monte : ' + await noms(0), await noms(0) === 'a vieille e b')
    await p.locator('#toutMontrer').click(); await fini(); vrai('« Tout montrer » éteint aussi le classement', await noms(0) === depart)
    await classer('Lumière'); await p.evaluate(() => api('/api/settings', { lang: 'en' })); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('à la réouverture, tout se montre, dans l\'ordre du temps', await noms(0) === depart)
    vrai('en anglais', (await bouton.innerText()).trim() === 'Best rated'); await bouton.click(); vrai('le menu aussi', (await menu.locator('button').allInnerTexts()).map(t => t.trim()).join() === 'Overall mark,Matches my request,Lighting,Visual quality,Environment rendering,Props and set accuracy,Directing,Acting,Actor likeness,Consistency and logic,Physics')
    vrai('aucune erreur dans la page', !erreurs.length)
    if (rates) throw new Error(rates + ' points à revoir')
  } catch (e) { rates++; console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n') + (erreurs.length ? ' ; page : ' + erreurs.join(' | ') : '')); if (p) await p.screenshot({ path: travail + '/classer_echec.png' }).catch(() => {}) }
  await b.close(); srv.kill(); process.exit(rates ? 1 : 0)
})()
