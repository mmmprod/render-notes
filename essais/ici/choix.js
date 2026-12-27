// Ici, sous Linux et sans frais : garder, ne pas garder ou refaire un rendu, le voir sur sa vignette avec sa note ; ouvrir son dossier, le renommer sans rien perdre.
// Usage : node choix.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', L = maison + '/Loin', N = R + '/NOTES_RENDUS', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }
const lu = f => fs.readFileSync(f, 'utf8'), la = f => fs.existsSync(f)

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 100 secondes'); process.exit(1) }, 1e5).unref()
  fs.rmSync(maison, { recursive: true, force: true }); for (const d of [R, L]) fs.mkdirSync(d, { recursive: true })
  const HF = 'hf_20250101_120000_0a1b2c3d.mp4', date = (f, i) => fs.utimesSync(f, 1.79e9 - i * 60, 1.79e9 - i * 60)
  ;[[HF, 'essai une minute.mp4'], ['deux.mp4', 'essai deux, été.mp4'], ['trois.mp4', 'essai une minute.mp4'], ['quatre.mp4', 'essai deux, été.mp4']].forEach(([n, de], i) => { fs.copyFileSync(videos + '/' + de, R + '/' + n); date(R + '/' + n, i) })
  fs.copyFileSync(videos + '/essai image.png', R + '/fixe.png'); fs.copyFileSync(videos + '/essai deux, été.mp4', L + '/kling_777.mp4'); date(L + '/kling_777.mp4', 9)
  fs.writeFileSync(R + '/COPILOTE.html', '<video src="trois.mp4">')
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R + ':' + L, ANNOTER_FOLDER: R + ':' + L } }); let dit = ''; srv.stdout.on('data', d => dit += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []; let p
  try {
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0]); await p.evaluate(() => api('/api/settings', { same: false })) /* ses vidéos sont des copies d'une même : meme.js s'occupe de la reprise */
    await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    await p.evaluate(l => api('/api/settings', { places: l }), [R, L]); await p.reload(); await p.locator('.carte').first().waitFor()
    const cas = n => p.locator('.case', { has: p.locator('.carte b', { hasText: n }) }), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() })
    const ouvrir = async n => { await cas(n).locator('.carte').click(); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n) }
    const rentrer = async () => { await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor(); await p.waitForFunction(() => !liste) }
    const cadre = n => cas(n).locator('.vue').evaluate(e => getComputedStyle(e).boxShadow.match(/rgba?\([^)]*\)/)[0]), avis = async n => (await cas(n).locator('.avis').count()) ? (await cas(n).locator('.avis').innerText()).replace(/\s+/g, ' ').trim() : ''
    const bouton = t => p.locator('#decision').getByRole('button', { name: t, exact: true }), presse = () => p.evaluate(() => [...document.querySelectorAll('#decision button')].map(b => b.getAttribute('aria-pressed')).join())

    // ---- les trois boutons
    const neutre = await cadre('quatre')
    await ouvrir(HF); vrai('trois boutons, dans l\'ordre', (await p.locator('#decision button').allInnerTexts()).join() === 'On garde,On garde pas,On refait')
    vrai('visibles sans rien défiler', await p.evaluate(() => { const r = $('decision')?.getBoundingClientRect(); return !!r && r.top >= 0 && r.bottom <= innerHeight }))
    if (rates) throw new Error('les boutons manquent')
    await bouton('On garde').click(); await calme()
    const D = N + '/' + HF.replace('.mp4', ''); vrai('choisi, il reste allumé', await presse() === 'true,false,false'); vrai('notes.json le garde', JSON.parse(lu(D + '/notes.json')).grade.decision === 'garde')
    vrai('Claude le lit, même sans étoile ni raison', lu(D + '/NOTES.md').includes('\n## Le rendu entier : pas encore de note, style : pas dit\n\n- Décision : on garde\n')); vrai('et dans l\'index', lu(N + '/INDEX.md').includes(', on garde'))
    await rentrer(); vrai('gardé sans étoiles : la vignette le dit', await avis(HF) === 'Gardé')
    await ouvrir(HF); vrai('rouvert, le choix est là', await presse() === 'true,false,false'); for (const [k, n] of [['lumiere', 4], ['jeu', 3]]) await p.locator(`.critere[data-k=${k}] button`).nth(n - 1).click(); await calme(); await rentrer()
    vrai('la note globale est sur la vignette', await avis(HF) === 'Gardé ★ 3,5')
    await ouvrir('deux.mp4'); await bouton('On garde pas').click(); await calme(); vrai('Claude lit le refus', lu(N + '/deux/NOTES.md').includes('- Décision : on ne garde pas\n')); await rentrer(); vrai('pas gardé', await avis('deux') === 'Pas gardé')
    await ouvrir('trois.mp4'); await bouton('On garde').click(); await bouton('On refait').click(); await calme(); vrai('un seul choix à la fois', await presse() === 'false,false,true'); vrai('Claude lit « on refait »', lu(N + '/trois/NOTES.md').includes('- Décision : on refait\n')); await rentrer()
    await ouvrir('quatre.mp4'); await p.locator('.critere[data-k=decor] button').nth(1).click(); await calme(); await rentrer(); vrai('sans choix, la note se voit quand même', await avis('quatre') === '★ 2')
    const c = {}; for (const n of [HF, 'deux', 'trois', 'quatre', 'kling']) c[n] = (await cadre(n)).match(/\d+/g).map(Number)
    console.log('    cadres', JSON.stringify(c), 'jamais ouvert', neutre)
    const [v, r, o, q] = [c[HF], c.deux, c.trois, c.quatre]; vrai('gardé est vert, pas gardé rouge, à refaire orange', v[1] > v[0] + 40 && v[1] > v[2] + 20 && r[0] > 180 && r[1] < 70 && r[2] < 70 && o[0] > 200 && o[1] > 110 && o[1] < 190 && o[2] < 90)
    vrai('sans choix, ni vert, ni rouge, ni orange', Math.max(...q.slice(0, 3)) - Math.min(...q.slice(0, 3)) < 25)
    await p.screenshot({ path: travail + '/choix_1_liste.png' })
    await ouvrir('trois.mp4'); await p.screenshot({ path: travail + '/choix_2_rendu.png' }); await bouton('On refait').click(); await calme(); vrai('recliquer l\'enlève', await presse() === 'false,false,false' && !('decision' in JSON.parse(lu(N + '/trois/notes.json')).grade) && !lu(N + '/trois/NOTES.md').includes('Décision')); await rentrer(); vrai('et la vignette redevient neutre', await avis('trois') === '')
    await ouvrir('fixe.png'); await bouton('On garde').click(); await calme(); await rentrer(); vrai('une image fixe aussi', await avis('fixe') === 'Gardé')

    // ---- la langue
    await p.evaluate(() => api('/api/settings', { lang: 'en' })); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('en anglais, sur la vignette', await avis(HF) === 'Kept ★ 3.5' && await avis('deux') === 'Not kept')
    await ouvrir('deux.mp4'); vrai('et sur les boutons', (await p.locator('#decision button').allInnerTexts()).join() === 'Keep,Don\'t keep,Redo'); await bouton('Redo').click(); await calme(); vrai('et pour Claude, même mot dans notes.json', lu(N + '/deux/NOTES.md').includes('- Decision: redo\n') && JSON.parse(lu(N + '/deux/notes.json')).grade.decision === 'refait'); await rentrer()
    await p.evaluate(() => api('/api/settings', { lang: 'fr' })); await p.reload(); await p.locator('.carte').first().waitFor()

    // ---- ouvrir le dossier
    const cocher = async n => { await cas(n).hover(); await cas(n).locator('.coche').click() }, visible = s => p.locator(s).isVisible()
    await cocher('deux'); vrai('une prise cochée : ouvrir son dossier, la renommer', await visible('#choixOu') && await visible('#choixNom')); await p.screenshot({ path: travail + '/choix_3_cochee.png' })
    await p.locator('#choixOu').click(); await pause(300); vrai('le dossier s\'ouvre, la vidéo sélectionnée', dit.includes('MONTRER ' + R + ' | deux.mp4\n'))
    await cocher('trois'); await p.locator('#choixOu').click(); await pause(300); vrai('deux cochées du même dossier : une fenêtre, les deux sélectionnées', dit.trim().split('\n').at(-1).split(' | ').slice(1).sort().join() === 'deux.mp4,trois.mp4'); vrai('renommer, une seule à la fois', !await visible('#choixNom')); await p.locator('#choixNon').click()

    // ---- renommer : tout suit
    const nommer = async (n, t) => { await cocher(n); await p.locator('#choixNom').click(); await p.locator('#renommer[open]').waitFor(); await p.locator('#nouveauNom').fill(t) }, valider = () => p.locator('#renommerOui').click(), refus = () => p.locator('#renommerNon').isVisible().then(() => p.locator('#renommerDit').innerText())
    // un raccord d'un autre rendu cite celui qui va changer de nom
    await p.evaluate(async f => { const r = await api('/api/open', { path: f + '/quatre.mp4' }); r.doc.notes = [{ n: 1, frame: 5, end: null, time: 0, endTime: 0, marks: [], text: 'x', cut: { file: f + '/hf_20250101_120000_0a1b2c3d.mp4', frame: 3, time: 0, w: 1280, h: 720, marks: [], kinds: ['Costume'] } }]; r.doc.next = 2; await api('/api/save?id=' + r.id, r.doc) }, R)
    const avantJson = JSON.parse(lu(D + '/notes.json')), octets = fs.readFileSync(R + '/' + HF)
    await cocher(HF); await p.locator('#choixNom').click(); await p.locator('#renommer[open]').waitFor(); vrai('le nom actuel est proposé, sans son extension, prêt à être remplacé', await p.evaluate(() => { const e = $('nouveauNom'); return document.activeElement === e && e.value === 'hf_20250101_120000_0a1b2c3d' && e.selectionStart === 0 && e.selectionEnd === e.value.length }))
    await p.screenshot({ path: travail + '/choix_4_renommer.png' })
    for (const [t, quoi] of [['a:b', 'caractère interdit'], ['  ', 'vide'], ['CON', 'réservé'], ['deux', 'déjà pris'], ['a/b', 'caractère interdit'], ['x'.repeat(260), 'trop long'], ['fini.', null]]) { if (!quoi) continue; await p.locator('#nouveauNom').fill(t); await valider(); await pause(250); const m = await refus(); vrai('refusé (' + quoi + ') : ' + m, m.length > 10 && await visible('#renommer') && la(R + '/' + HF)) }
    await p.locator('#nouveauNom').fill('Le père crie, plan 3'); await p.keyboard.press('Enter'); await p.waitForFunction(() => !$('renommer').open); await cas('Le père crie').waitFor()
    const nv = R + '/Le père crie, plan 3.mp4', D2 = N + '/Le père crie, plan 3'; vrai('la vidéo a son nouveau nom, intacte', la(nv) && !la(R + '/' + HF) && fs.readFileSync(nv).equals(octets)); vrai('ses notes ont suivi, dossier compris', la(D2 + '/notes.json') && !la(D))
    const j = JSON.parse(lu(D2 + '/notes.json')); vrai('choix, étoiles, tout est là', j.file === nv && JSON.stringify(j.grade) === JSON.stringify(avantJson.grade) && j.size === avantJson.size); vrai('l\'ancien nom reste écrit pour Claude, dans les notes et l\'index', lu(D2 + '/NOTES.md').includes('- Ancien nom : ' + HF + '\n') && lu(N + '/INDEX.md').includes(HF) && j.names.join() === HF)
    vrai('sur la vignette aussi', await avis('Le père crie') === 'Gardé ★ 3,5'); vrai('le raccord d\'un autre rendu cite le nouveau nom', JSON.parse(lu(N + '/quatre/notes.json')).notes[0].cut.file === nv && lu(N + '/quatre/NOTES.md').includes('Le père crie, plan 3.mp4') && !lu(N + '/quatre/NOTES.md').includes(HF))
    await ouvrir('Le père crie, plan 3.mp4'); await p.locator('.critere[data-k=jeu] button').nth(3).click(); await calme(); await rentrer(); vrai('noter ensuite garde l\'ancien nom', lu(D2 + '/NOTES.md').includes('- Ancien nom : ' + HF) && await avis('Le père crie') === 'Gardé ★ 4')
    await nommer('Le père crie', 'cri.mp4'); await valider(); await cas('cri.mp4').waitFor(); vrai('l\'extension tapée n\'est pas doublée', la(R + '/cri.mp4')); vrai('deux renommages : les deux anciens noms', JSON.parse(lu(N + '/cri/notes.json')).names.join('|') === HF + '|Le père crie, plan 3.mp4')
    // jamais annoté : l'ancien nom s'écrit quand même. Et deux rendus de même nom ne se volent pas leurs notes.
    await ouvrir('trois.mp4'); await p.locator('#raison').fill('la mienne'); await calme(); await rentrer(); await nommer('trois', 'cri 2'); await p.waitForFunction(() => $('renommerOu').textContent.includes('COPILOTE')); vrai('elle prévient qu\'un copilote cite ce nom', (await p.locator('#renommerOu').innerText()).startsWith('Attention')); await p.screenshot({ path: travail + '/choix_5_copilote.png' }); await p.locator('#renommerNon').click(); vrai('Annuler ne change rien', la(R + '/trois.mp4')); await p.locator('#choixNon').click()
    // même nom ailleurs, taille différente : dossiers « clip » et « clip_2 »
    fs.mkdirSync(R + '/A'); fs.mkdirSync(R + '/B'); fs.copyFileSync(videos + '/essai une minute.mp4', R + '/A/clip.mp4'); fs.copyFileSync(videos + '/essai deux, été.mp4', R + '/B/clip.mp4')
    const ap = await p.evaluate(async R => { for (const [d, w] of [['A', 'note A'], ['B', 'note B']]) { const r = await api('/api/open', { path: R + '/' + d + '/clip.mp4' }); r.doc.grade = { style: '', why: w }; await api('/api/save?id=' + r.id, r.doc) }
      const l = (await api('/api/recents?video=99')).video.filter(x => x.name === 'clip.mp4' && x.dir.endsWith('A')); await api('/api/rename', { id: l[0].id, name: 'autre' }); const r = await api('/api/open', { path: R + '/B/clip.mp4' }), s = await api('/api/open', { path: R + '/A/autre.mp4' }); return [r.doc.grade?.why, s.doc.grade?.why] }, R); vrai('deux rendus de même nom : chacun garde ses notes ' + ap, ap.join() === 'note B,note A')
    // rangée par l'app à côté de ses notes : la copie et l'originale changent ensemble
    await p.evaluate(() => lister()); await ouvrir('kling_777.mp4'); await bouton('On garde').click(); await calme(); await rentrer(); vrai('copie rangée avec ses notes', la(N + '/kling_777/kling_777.mp4')); await nommer('kling_777', 'la chute'); await valider(); await cas('la chute').waitFor()
    vrai('la copie et l\'originale changent ensemble, une seule vignette', la(N + '/la chute/la chute.mp4') && la(L + '/la chute.mp4') && !la(L + '/kling_777.mp4') && await cas('la chute').count() === 1 && await cas('kling_777').count() === 0 && await avis('la chute') === 'Gardé')
    await cas('la chute').locator('.carte').click(); await p.waitForFunction(() => cur && document.title === 'la chute.mp4' && el && !$('attente').textContent); vrai('elle se rouvre avec son choix', await presse() === 'true,false,false'); await rentrer()
    // un échec en route : tout revient
    fs.mkdirSync(R + '/C'); fs.copyFileSync(videos + '/essai une minute.mp4', R + '/C/jamais.mp4'); await p.evaluate(() => lister()); await cas('jamais').waitFor()
    fs.mkdirSync(N + '/INDEX.md.tmp', { recursive: true }); await nommer('jamais', 'raté'); await valider(); await pause(400); vrai('une écriture qui échoue : rien n\'a changé, et c\'est dit : ' + await refus(), la(R + '/C/jamais.mp4') && !la(R + '/C/raté.mp4') && !la(N + '/raté') && (await refus()).length > 10); fs.rmdirSync(N + '/INDEX.md.tmp')
    await valider(); await cas('raté').waitFor(); vrai('au deuxième essai ça passe, ancien nom écrit alors qu\'il n\'avait pas de notes', lu(N + '/raté/NOTES.md').includes('- Ancien nom : jamais.mp4'))
    vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
    if (rates) throw new Error(rates + ' points à revoir')
  } catch (e) { try { await p.screenshot({ path: travail + '/choix_echec.png' }) } catch { } ; throw new Error(e.message + ' ; page : ' + erreurs.join(' | ')) } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
