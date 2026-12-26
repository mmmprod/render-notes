// Ici, sous Linux et sans frais : retoucher un tracé déjà posé, par la vraie souris et le vrai clavier. Étirer une flèche par ses deux bouts,
// la déplacer ; un entourage reste à main levée ; effacer l'un ou l'autre, revenir en arrière ; sur le brouillon, sur une note ajoutée, zoomé, en raccord.
// Usage : node retouches.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', pause = t => new Promise(f => setTimeout(f, t))
const vrai = (q, b) => { if (!b) throw new Error(q); console.log('OK  ' + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 115 secondes'); process.exit(1) }, 115e3).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  fs.copyFileSync(videos + '/essai une minute.mp4', R + '/a noter.mp4')
  const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R } })
  let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log('serveur : ' + d))
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] })
  let p
  try {
    for (let i = 0; i < 100 && !url.includes('\n'); i++) await pause(50)
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); const erreurs = []; p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message))
    const photo = n => p.screenshot({ path: `${travail}/retouches_${n}.png` })
    const ouvrir = async () => { await p.locator('.carte').first().click(); await p.waitForFunction(() => cur && el && !$('attente').textContent); await p.evaluate(() => pose()) }
    const rentrer = async () => { await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor() }
    const va = n => p.evaluate(async n => { aller(n - 1); await pose() }, n), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); while (enCours) await new Promise(f => setTimeout(f, 50)); await flush() })
    const D = R + '/NOTES_RENDUS/a noter', json = () => JSON.parse(fs.readFileSync(D + '/notes.json')), date = f => fs.statSync(D + '/images/' + f).mtimeMs
    // un point de l'image, en parts de l'image, vers l'écran, et l'inverse d'un glissé
    const ecran = (x, y, c = 2) => p.evaluate(([x, y, c]) => { const r = scene.getBoundingClientRect(), b = place(c); return [r.left + b.x + x * b.w, r.top + b.y + y * b.h] }, [x, y, c])
    const glisse = async (a, z, c = 2) => { const [x, y] = await ecran(...a, c), [u, v] = await ecran(...z, c); await p.mouse.move(x, y); await p.mouse.down(); await p.mouse.move((x + u) / 2, (y + v) / 2); await p.mouse.move(u, v); await p.mouse.up() }
    const poignee = async (h, z) => { const [x, y] = await p.evaluate(h => { const t = tenu(), r = scene.getBoundingClientRect(), q = poignees(t.o.marks[t.k], place(t.c)).find(q => q[0] === h); return [r.left + q[1], r.top + q[2]] }, h)
      await p.mouse.move(x, y); const forme = await p.evaluate(() => scene.style.cursor); await p.mouse.down(); await p.mouse.move(x + z[0] / 2, y + z[1] / 2); await p.mouse.move(x + z[0], y + z[1]); await p.mouse.up(); return forme }
    const marques = () => p.evaluate(() => cur.doc.draft ? cur.doc.draft.marks : [])
    const bords = P => { const x = P.map(q => q[0]), y = P.map(q => q[1]); return [Math.min(...x), Math.min(...y), Math.max(...x), Math.max(...y)] }
    const pres = (a, z, e = .006) => a.every((v, i) => Math.abs(v - z[i]) < e)
    const boucle = async (x, y, rx, ry, c = 2) => { const q = []; for (let i = 0; i <= 24; i++) q.push(await ecran(x + rx * Math.cos(i / 24 * 6.28), y + ry * Math.sin(i / 24 * 6.28), c)); await p.mouse.move(...q[0]); await p.mouse.down(); for (const e of q) await p.mouse.move(...e); await p.mouse.up() }
    await p.goto(url.trim())
    try {
      await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor(); await ouvrir()
      const arriere = p.locator('#defaire'), effacer = p.locator('#gommer')
      vrai('rien de posé : les deux boutons sont éteints', await arriere.isDisabled() && await effacer.isDisabled())

      // ---- la flèche
      await va(100); await p.locator('#tFleche').click(); await glisse([.3, .3], [.5, .5])
      let m = (await marques())[0]; vrai('une flèche posée', m.t === 'fleche' && pres([...m.pts[0], ...m.pts[1]], [.3, .3, .5, .5])); vrai('les deux boutons s\'allument', await arriere.isEnabled() && await effacer.isEnabled()); await photo('1_fleche')
      const bx = await p.evaluate(() => place(2).w), by = await p.evaluate(() => place(2).h)
      await poignee('b', [.2 * bx, -.1 * by]); m = (await marques())[0]; vrai('étirée par la pointe, la queue ne bouge pas', pres([...m.pts[0], ...m.pts[1]], [.3, .3, .7, .4]))
      await poignee('a', [-.1 * bx, .3 * by]); m = (await marques())[0]; vrai('étirée par la queue, la pointe ne bouge pas', pres([...m.pts[0], ...m.pts[1]], [.2, .6, .7, .4]))
      await glisse([.45, .5], [.5, .6]); m = (await marques())[0]; vrai('prise par son milieu, elle se déplace sans changer', (await marques()).length === 1 && pres([...m.pts[0], ...m.pts[1]], [.25, .7, .75, .5]))
      await poignee('b', [2 * bx, 0]); m = (await marques())[0]; vrai('elle ne sort pas de l\'image', m.pts[1][0] === 1); await p.keyboard.press('Control+z')
      vrai('Ctrl + Z juste après, le curseur est dans la case de texte vide', pres((await marques())[0].pts[1], [.75, .5]))
      await arriere.click(); await arriere.click(); await arriere.click(); m = (await marques())[0]; vrai('En arrière, trois fois : comme au premier tracé', pres([...m.pts[0], ...m.pts[1]], [.3, .3, .5, .5]))
      await arriere.click(); vrai('une fois de plus : plus rien, boutons éteints', (await marques()).length === 0 && await arriere.isDisabled() && await effacer.isDisabled())

      // ---- l'entourage
      await p.locator('#tEntourer').click(); await boucle(.5, .5, .1, .12); const rond = JSON.stringify((await marques())[0].pts); await photo('2_boucle')
      vrai('un entourage n\'a ni poignée ni cadre', await p.evaluate(() => poignees(tenu().o.marks[0], place(2)).length === 0))
      await glisse(JSON.parse(rond)[0], [.8, .8]); vrai('glisser depuis son trait dessine un autre tracé, lui ne bouge pas', (await marques()).length === 2 && JSON.stringify((await marques())[0].pts) === rond); await arriere.click(); vrai('En arrière enlève le second', (await marques()).length === 1)

      // ---- choisir puis effacer
      await boucle(.15, .2, .05, .08); vrai('deux tracés', (await marques()).length === 2); const premier = (await marques())[0].pts; await glisse(premier[0], premier[0]); vrai('un clic sur son trait le choisit, sans poser de point', (await marques()).length === 2 && await p.evaluate(() => pris.k === 0 && pris.vu)); await photo('3_choisi'); await effacer.click()
      vrai('Effacer enlève celui qu\'on a choisi, pas le dernier', (await marques()).length === 1 && bords((await marques())[0].pts)[0] < .2); await arriere.click(); vrai('En arrière le remet', (await marques()).length === 2)
      await p.keyboard.press('Delete'); vrai('la touche Suppr aussi', (await marques()).length === 1); await p.keyboard.press('Control+z')
      await p.locator('#texte').fill('la main'); await p.keyboard.press('Delete'); vrai('en écrivant, Suppr reste au texte', (await marques()).length === 2 && await p.locator('#texte').inputValue() === 'la main')
      await p.keyboard.press('Control+z'); vrai('en écrivant, Ctrl + Z reste au texte', (await marques()).length === 2); await p.locator('#texte').fill('la main')

      // ---- changer d'image
      await p.locator('#texte').blur(); await effacer.click(); const reste = (await marques())[0].pts; await glisse(reste[0], reste[0]); await effacer.click(); vrai('tout effacé, le texte reste', (await marques()).length === 0 && await p.locator('#texte').inputValue() === 'la main')
      await va(200); await boucle(.5, .5, .1, .1); await arriere.click(); vrai('un tracé ne revient pas sur une autre image', (await marques()).length === 0 && await arriere.isDisabled())

      // ---- zoomé
      await boucle(.5, .5, .08, .1); const [cx, cy] = await ecran(.5, .5); await p.mouse.move(cx, cy); await p.mouse.wheel(0, -400); await pause(150)
      const z = await p.evaluate(() => [place(2).w, place(2).h]); vrai('l\'image est zoomée', z[0] > bx * 1.2); await p.locator('#tFleche').click(); await glisse([.45, .5], [.55, .5]); await poignee('b', [.02 * z[0], 0]); vrai('zoomé, la pointe suit la souris', pres((await marques())[1].pts[1], [.57, .5], .003)); await photo('4_zoom')
      await p.evaluate(() => { window.z0 = 1 }); await p.locator('#zoom').click(); await pause(100)

      // ---- une note ajoutée
      await p.locator('#ajouter').click(); await calme(); vrai('la note est ajoutée', json().notes.length === 1 && fs.existsSync(D + '/images/N01_F0200_note.jpg')); vrai('rien à défaire sur une note neuve', await arriere.isDisabled())
      const avant = fs.readFileSync(D + '/images/N01_F0200_note.jpg'), detail = fs.readFileSync(D + '/images/N01_F0200_zoom.jpg'), brut = fs.readFileSync(D + '/images/N01_F0200_brut.jpg'); const ancien = json().notes[0].marks[0].pts
      await glisse(ancien[0], ancien[0]); vrai('son entourage se choisit', await effacer.isEnabled()); await glisse([.5, .5], [.5, .5]); vrai('sa flèche aussi', await p.evaluate(() => fleche(pris))); await poignee('a', [-.2 * bx, 0]); await calme()
      vrai('étirée après coup, c\'est écrit, l\'entourage n\'a pas bougé', pres(json().notes[0].marks[1].pts[0], [.25, .5]) && JSON.stringify(json().notes[0].marks[0].pts) === JSON.stringify(ancien)); vrai('ses images sont refaites, pas l\'image nue', !avant.equals(fs.readFileSync(D + '/images/N01_F0200_note.jpg')) && !detail.equals(fs.readFileSync(D + '/images/N01_F0200_zoom.jpg')) && brut.equals(fs.readFileSync(D + '/images/N01_F0200_brut.jpg'))); await photo('5_note')
      await va(300); await arriere.click(); await calme(); vrai('En arrière y retourne et la remet', pres(json().notes[0].marks[1].pts[0], [.45, .5]) && await p.evaluate(() => ici()) === 199)
      await p.evaluate(() => pose()); await glisse([.5, .5], [.5, .5]); await effacer.click(); await glisse(ancien[0], ancien[0]); await effacer.click(); await calme(); vrai('ses tracés effacés : la note et son texte restent, le détail part', json().notes[0].marks.length === 0 && json().notes[0].text === 'la main' && !fs.existsSync(D + '/images/N01_F0200_zoom.jpg') && fs.existsSync(D + '/images/N01_F0200_note.jpg'))
      vrai('NOTES.md suit', !fs.readFileSync(D + '/NOTES.md', 'utf8').includes('_zoom')); await arriere.click(); await calme(); vrai('En arrière : le tracé et son détail reviennent', json().notes[0].marks.length === 1 && fs.existsSync(D + '/images/N01_F0200_zoom.jpg'))

      // ---- relu après réouverture
      await va(400); await p.locator('#tFleche').click(); await glisse([.4, .4], [.6, .6]); await poignee('b', [.1 * bx, 0]); await calme(); await rentrer(); await ouvrir()
      m = (await marques())[0]; vrai('rouverte : la flèche étirée est là', pres(m.pts[1], [.7, .6])); vrai('En arrière l\'enlève quand même', await arriere.isEnabled()); await arriere.click(); vrai('elle est partie', (await marques()).length === 0)

      // ---- raccord : chaque plan a ses tracés
      await va(500); await p.locator('#raccord').click(); await p.waitForFunction(() => coupe() && !bascule); await p.evaluate(() => pose()); await p.locator('#tEntourer').click()
      await boucle(.5, .5, .1, .1, 1); await boucle(.5, .5, .1, .1, 2); const deux = () => p.evaluate(() => [cur.doc.draft.cut.marks, cur.doc.draft.marks]); let [u, v] = await deux(); vrai('un tracé sur chaque plan', u.length === 1 && v.length === 1); await photo('6_raccord')
      await glisse(u[0].pts[0], u[0].pts[0], 1); await effacer.click(); [u, v] = await deux(); vrai('effacé sur le plan 1, celui du plan 2 reste', u.length === 0 && v.length === 1); await arriere.click(); [u] = await deux(); vrai('et il revient', u.length === 1)

      // ---- un point : on le prend et on le pose ailleurs ; un entourage se prend par son numéro
      const numero = async (z, c = 2) => { const [x, y] = await p.evaluate(c => { const l = listes().find(l => l.c === c), n = noteDe(l.o), r = scene.getBoundingClientRect(), [x, y, w, f] = pastille(cx, l.o.marks[0], place(c), 3, n ? n.n : cur.doc.next); return [r.left + x + w / 2, r.top + y + f * .67] }, c)
        await p.mouse.move(x, y); const forme = await p.evaluate(() => scene.style.cursor); await p.mouse.down(); await p.mouse.move(x + z[0] / 2, y + z[1] / 2); await p.mouse.move(x + z[0], y + z[1]); await p.mouse.up(); return forme }
      const image = f => fs.readFileSync(D + '/images/' + f), change = (a, f) => !a.equals(image(f))
      await p.locator('#raccord').click(); await p.waitForFunction(() => !coupe()); await calme(); for (let i = 0; i < 9 && (await marques()).length; i++) await arriere.click()
      await va(600); await glisse([.5, .5], [.5, .5]); vrai('un clic pose un point', (await marques()).length === 1 && (await marques())[0].t === 'point'); await glisse([.5, .5], [.7, .3])
      vrai('un point se prend et se pose ailleurs, sans en créer un autre', (await marques()).length === 1 && (await marques())[0].t === 'point' && pres((await marques())[0].pts[0], [.7, .3])); await photo('7_point')
      await arriere.click(); vrai('En arrière le remet où il était', pres((await marques())[0].pts[0], [.5, .5])); vrai('pris par son numéro : la main', await numero([.1 * bx, .1 * by]) === 'move' && pres((await marques())[0].pts[0], [.6, .6]) && (await marques()).length === 1)
      await p.locator('#texte').fill('la botte'); await p.locator('#ajouter').click(); await calme(); const nn = json().notes.at(-1).n, N = 'N0' + nn + '_F0600_', autres = () => JSON.stringify(json().notes.filter(n => n.n !== nn)), texte = () => fs.readFileSync(D + '/NOTES.md', 'utf8')
      const [a1, a2, a3, a4, a5] = [image(N + 'note.jpg'), image(N + 'zoom.jpg'), image(N + 'brut.jpg'), autres(), json().notes.at(-1).time]; const avantTexte = texte()
      await glisse([.6, .6], [.2, .4]); await calme(); let n1 = json().notes.find(n => n.n === nn); await photo('8_point_note')
      vrai('le point d\'une note ajoutée se déplace, aucun brouillon n\'est créé', pres(n1.marks[0].pts[0], [.2, .4]) && n1.marks.length === 1 && !json().draft); vrai('son texte, son numéro et son image du film ne changent pas', n1.text === 'la botte' && n1.time === a5 && n1.frame === 599)
      vrai('image annotée et détail refaits, image nue intacte', change(a1, N + 'note.jpg') && change(a2, N + 'zoom.jpg') && !change(a3, N + 'brut.jpg')); vrai('NOTES.md suit la nouvelle position', texte() !== avantTexte && texte().includes('la botte')); vrai('les autres notes n\'ont pas bougé', autres() === a4)
      const zone = p.locator(`.note[data-n="${nn}"] textarea`); await zone.fill('la botte gauche'); await zone.blur(); await calme(); n1 = json().notes.find(n => n.n === nn); vrai('le texte d\'une note ajoutée se corrige', n1.text === 'la botte gauche' && pres(n1.marks[0].pts[0], [.2, .4]) && texte().includes('la botte gauche'))
      await rentrer(); await ouvrir(); await va(600); await glisse([.2, .4], [.3, .5]); await calme(); vrai('rouvert plus tard, il se déplace encore', pres(json().notes.find(n => n.n === nn).marks[0].pts[0], [.3, .5]))

      await va(650); await boucle(.5, .5, .1, .12); const forme = bords((await marques())[0].pts); await numero([.2 * bx, .1 * by]); vrai('un entourage se déplace par son numéro, sans changer de forme', (await marques()).length === 1 && pres(bords((await marques())[0].pts), [forme[0] + .2, forme[1] + .1, forme[2] + .2, forme[3] + .1]))
      await arriere.click(); await arriere.click()

      // ---- un raccord déjà ajouté : ses deux plans
      await va(700); await p.locator('#raccord').click(); await p.waitForFunction(() => coupe() && !bascule); await p.evaluate(() => pose()); await va(720); await glisse([.5, .5], [.5, .5], 1); await glisse([.5, .5], [.5, .5], 2); await p.locator('#ajouter').click(); await calme()
      const rr = json().notes.at(-1), K = 'N' + String(rr.n).padStart(2, '0') + '_F0'; vrai('un raccord ajouté, un point sur chaque plan', rr.cut.marks.length === 1 && rr.marks.length === 1 && rr.frame === 719 && rr.cut.frame === 699); const [r1, r2, r3, r4] = ['720_raccord.jpg', '720_zoom.jpg', '700_avant.jpg', '700_zoomavant.jpg'].map(f => image(K + f))
      await glisse([.5, .5], [.3, .3]); await calme(); let q = json().notes.at(-1); vrai('le point du plan 2 se déplace, images refaites, plan 1 gardé à l\'octet près', pres(q.marks[0].pts[0], [.3, .3]) && pres(q.cut.marks[0].pts[0], [.5, .5]) && change(r1, K + '720_raccord.jpg') && change(r2, K + '720_zoom.jpg') && !change(r3, K + '700_avant.jpg'))
      const r5 = image(K + '720_raccord.jpg'); await va(700); await glisse([.5, .5], [.8, .6]); await calme(); q = json().notes.at(-1); vrai('celui du plan 1 aussi', pres(q.cut.marks[0].pts[0], [.8, .6]) && pres(q.marks[0].pts[0], [.3, .3]) && change(r5, K + '720_raccord.jpg') && change(r4, K + '700_zoomavant.jpg') && !json().draft)
      await arriere.click(); await calme(); vrai('En arrière le remet', pres(json().notes.at(-1).cut.marks[0].pts[0], [.5, .5])); await p.evaluate(() => pose()); await glisse([.5, .5], [.5, .5]); await effacer.click(); await calme(); vrai('effacé sur le plan 1, son détail part, le raccord reste', json().notes.at(-1).cut.marks.length === 0 && !fs.existsSync(D + '/images/' + K + '700_zoomavant.jpg') && fs.existsSync(D + '/images/' + K + '720_raccord.jpg'))

      // ---- la barre de temps : le numéro d'une note se glisse vers la bonne image, les pattes d'un passage changent ses bouts
      const versImage = async (sel, i) => { const h = await p.locator(sel).boundingBox(), r = await p.locator('#piste').boundingBox(), x = r.x + (i - 1) / 1439 * r.width, y = h.y + h.height / 2; await p.mouse.move(h.x + h.width / 2, y); await p.mouse.down(); await p.mouse.move(h.x + h.width / 2 + 6, y); await p.mouse.move((h.x + x) / 2, y); await p.mouse.move(x, y); await p.mouse.up() }
      const rep = n => `#reperes .rep:text-is("${n}")`, note = n => json().notes.find(q => q.n === n), dans = n => fs.readdirSync(D + '/images').filter(f => f.startsWith('N' + String(n).padStart(2, '0') + '_')).sort().map(f => f.slice(4)).join(' ')
      await p.locator(rep(nn)).click(); vrai('un simple clic sur le numéro y va, sans rien changer', await p.evaluate(() => ici()) === 599 && note(nn).frame === 599); const im0 = image(N + 'brut.jpg'), pt = JSON.stringify(note(nn).marks)
      await versImage(rep(nn), 1000); await calme(); const f1 = note(nn).frame + 1; vrai('glissé, la note va sur la nouvelle image, à ' + f1, Math.abs(f1 - 1000) <= 1 && Math.abs(note(nn).time - (f1 - 1) / 24) < .001 && await p.evaluate(() => ici()) === f1 - 1)
      vrai('texte et point gardés', note(nn).text === 'la botte gauche' && JSON.stringify(note(nn).marks) === pt); const F1 = 'F' + String(f1).padStart(4, '0'); vrai('ses images sont celles du nouvel endroit, les anciennes sont parties', dans(nn) === ['brut', 'note', 'zoom'].map(k => F1 + '_' + k + '.jpg').join(' ') && change(im0, 'N0' + nn + '_' + F1 + '_brut.jpg'))
      vrai('NOTES.md suit', texte().includes('image ' + f1 + ',') && !texte().includes('N0' + nn + '_F0600')); await photo('9_barre'); await arriere.click(); await calme(); vrai('En arrière la remet où elle était, avec ses images', note(nn).frame === 599 && dans(nn) === 'F0600_brut.jpg F0600_note.jpg F0600_zoom.jpg' && change(im0, N + 'brut.jpg') === false)
      await versImage(rep(rr.n) + ' >> nth=1', 900); await calme(); const f2 = String(note(rr.n).frame + 1).padStart(4, '0'); vrai('le plan 2 d\'un raccord aussi, le plan 1 reste', Math.abs(+f2 - 900) <= 1 && note(rr.n).cut.frame === 699 && dans(rr.n) === ['F0700_avant.jpg', `F${f2}_brut.jpg`, `F${f2}_raccord.jpg`, `F${f2}_zoom.jpg`].join(' '))
      await versImage(rep(rr.n) + ' >> nth=0', 750); await calme(); const f3 = String(note(rr.n).cut.frame + 1).padStart(4, '0'); vrai('et le plan 1', Math.abs(+f3 - 750) <= 1 && note(rr.n).frame + 1 === +f2 && dans(rr.n) === [`F${f3}_avant.jpg`, `F${f2}_brut.jpg`, `F${f2}_raccord.jpg`, `F${f2}_zoom.jpg`].sort().join(' '))

      await va(100); await p.keyboard.press('i'); await va(160); await p.keyboard.press('o'); await p.locator('#pasbon').click(); await calme(); const pn = json().notes.at(-1).n, P0 = note(pn); vrai('un passage de 100 à 160', P0.frame === 99 && P0.end === 159); await photo('10_passage')
      await versImage('#reperes .bout.out', 300); await calme(); vrai('sa fin se change seule', note(pn).frame === 99 && Math.abs(note(pn).end - 299) <= 1 && Math.abs(note(pn).endTime - note(pn).end / 24) < .001 && dans(pn) === 'F0100_brut.jpg F0100_note.jpg')
      await versImage('#reperes .bout.in', 250); await calme(); let P1 = note(pn); vrai('son début aussi, ses images suivent', Math.abs(P1.frame - 249) <= 1 && Math.abs(P1.end - 299) <= 1 && dans(pn) === [`F0${P1.frame + 1}_brut.jpg`, `F0${P1.frame + 1}_note.jpg`].join(' '))
      await versImage(rep('✕ ' + pn), 400); await calme(); const P2 = note(pn); vrai('par son numéro il se déplace entier', Math.abs(P2.frame - 399) <= 1 && P2.end - P2.frame === P1.end - P1.frame && P2.verdict === 'pas bon'); await versImage(rep('✕ ' + pn), 1440); await calme(); vrai('il ne sort pas du film', note(pn).end === 1439 && note(pn).frame === 1439 - (P1.end - P1.frame))
      await versImage('#reperes .bout.out', 10); await calme(); vrai('la fin reste après le début', note(pn).end === note(pn).frame + 1); for (let i = 0; i < 5; i++) await arriere.click(); await calme(); vrai('En arrière, cinq fois : le passage d\'origine', JSON.stringify(note(pn)) === JSON.stringify(P0) && dans(pn) === 'F0100_brut.jpg F0100_note.jpg')
      vrai('aucune erreur dans la page', erreurs.length === 0 || (console.log(erreurs), false)); console.log('TOUT EST BON')
    } catch (e) { await photo('echec').catch(() => {}); console.log(erreurs); throw e }
  } catch (e) { console.log('RATÉ : ' + e.message.split('\n')[0]); process.exitCode = 1 } finally { await b.close(); srv.kill() }
})()
