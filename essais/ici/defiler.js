// Ici, sous Linux et sans frais : défiler à la souris sans attendre, et retrouver sa place après une fermeture.
// Le numéro de chaque image est lu dans ses pixels. Usage : node defiler.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', pause = t => new Promise(f => setTimeout(f, t))
const vrai = (q, b) => { if (!b) throw new Error(q); console.log('OK  ' + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 90 secondes'); process.exit(1) }, 9e4).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true }); const noms = ['essai une minute.mp4', 'essai deux, été.mp4']; for (const n of noms) fs.copyFileSync(videos + '/' + n, R + '/' + n)
  const lancer = async () => { const srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R } }); let url = ''; srv.stdout.on('data', d => url += d); srv.stderr.on('data', d => console.log('serveur : ' + d)); while (!url.includes('\n')) await pause(30); return { srv, url: url.trim() } }
  let { srv, url } = await lancer()
  const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] })
  try {
    const erreurs = [], page = async () => { const p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(20000); p.on('pageerror', e => erreurs.push(e.message)); return p }
    let p = await page(); const ouverte = n => p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n)
    const LIRE = `(s=>{const k=document.createElement('canvas');k.width=1280;k.height=720;const g=k.getContext('2d',{willReadFrequently:true});g.drawImage(s,0,0,1280,720);let n=0;const u=1280*.9/14;for(let i=2;i<14;i++)n=n*2+(g.getImageData(Math.round(64+i*u+u/2-2),Math.round(604+39),1,1).data[0]>128?1:0);return n})`
    await p.goto(url); await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    for (const n of noms) {
      await p.locator('.carte', { hasText: n }).click(); await ouverte(n); await p.waitForFunction(() => reserve.filter(Boolean).length === pts.length)
      const faux = await p.evaluate(async L => { const lire = eval(L), l = []; for (let i = 0; i < pts.length; i += Math.max(1, pts.length >> 7)) { const im = await createImageBitmap(new Blob([reserve[i]])), v = lire(im); im.close(); if (v !== i + 1) l.push(i + 1 + ' est ' + v) } return l }, LIRE)
      vrai(n + ' : chaque image de la réserve est la bonne' + faux.slice(0, 5).join(', '), !faux.length)
      const x = await p.locator('#piste').boundingBox(), y = x.y + 20, a = u => x.x + u * x.width; let bons = 0
      await p.mouse.move(a(.02), y); await p.mouse.down()
      for (let i = 1; i <= 60; i++) { const u = .02 + .96 * (i <= 30 ? i / 30 : 2 - i / 30); await p.mouse.move(a(u), y); await pause(25); bons += await p.evaluate(L => eval(L)(provisoire() || el) === ici() + 1, LIRE) }
      vrai(`${n} : pendant le glissé, l'image montrée est celle de la souris, ${bons} fois sur 60`, bons >= 54)
      await p.mouse.move(a(.61), y); await p.mouse.up(); await p.evaluate(() => pose()); vrai(n + ' : au lâcher, la vraie image, exacte', await p.evaluate(L => !provisoire() && shown === ici() && eval(L)(el) === ici() + 1, LIRE))
      await p.keyboard.press(' '); await pause(700); vrai(n + ' : la lecture repart de là', await p.evaluate(() => playing && shown > pts.length * .6)); await p.keyboard.press(' '); await p.evaluate(() => pose())
      await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor(); vrai('la réserve est rendue en partant', await p.evaluate(() => !reserve.length && !usine && !apercu))
    }
    vrai('« Qualité graphique » a remplacé « Qualité du rendu »', await p.evaluate(() => $('etoiles').textContent.includes('Qualité graphique') && !$('etoiles').textContent.includes('Qualité du rendu')))

    // ---- fermer et rouvrir : au même rendu, à la même image, avec ce qui était en cours
    await p.locator('.carte', { hasText: noms[0] }).click(); await ouverte(noms[0]); await p.evaluate(async () => { aller(776); await pose() }); await p.locator('#texte').fill('pas fini'); await p.locator('.critere[data-k=qualite] button').nth(3).click(); await p.locator('#texte').blur(); await p.evaluate(async () => { aller(900); await pose() }); await pause(1100)
    await p.close(); srv.kill(); await pause(200); ({ srv, url } = await lancer()); p = await page(); await p.goto(url); await ouverte(noms[0]); await p.evaluate(() => pose())
    vrai('après une fermeture, elle revient au même rendu, à la même image', await p.evaluate(() => ici() === 900)); vrai('et la note en cours et les étoiles sont là', await p.evaluate(() => $('texte').value === 'pas fini' && cur.doc.draft.frame === 776 && cur.doc.grade.stars.qualite === 4))
    vrai('Claude lit « Qualité graphique »', fs.readFileSync(R + '/NOTES_RENDUS/essai une minute/NOTES.md', 'utf8').includes('- Qualité graphique : 4 sur 5'))
    vrai('dix critères, « Fidèle à ma demande » en tête, le décor après la qualité graphique', await p.evaluate(() => [...document.querySelectorAll('.critere span')].map(e => e.textContent).join()) === 'Fidèle à ma demande,Lumière,Qualité graphique,Rendu du décor,Fidélité objets et décor,Mise en scène,Jeu d\'acteur,Fidélité du comédien,Cohérence et logique,Physique')
    const lu = () => fs.readFileSync(R + '/NOTES_RENDUS/essai une minute/NOTES.md', 'utf8')
    vrai('des notes d\'avant gardent leur moyenne, le nouveau critère y est n/a', lu().includes('Le rendu entier : 4 étoiles sur 5') && lu().includes('- Fidèle à ma demande : n/a') && lu().includes('- Rendu du décor : n/a') && lu().includes('- Fidélité objets et décor : n/a') && lu().includes('- Fidélité du comédien : n/a') && lu().includes('- Cohérence et logique : n/a'))
    await p.locator('.critere[data-k=prompt] button').nth(1).click(); await p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() }); vrai('noté, il compte dans la moyenne, à l\'écran et pour Claude', (await p.locator('#globale').textContent()).includes('3 sur 5') && lu().includes('- Fidèle à ma demande : 2 sur 5') && lu().includes('Le rendu entier : 3 étoiles sur 5'))
    await p.locator('.critere[data-k=decor] button').nth(0).click(); await p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() }); vrai('le décor raté compte dans la moyenne', lu().includes('- Rendu du décor : 1 sur 5') && lu().includes('Le rendu entier : 2,3 étoiles sur 5'))
    vrai('les dix critères et la note globale tiennent à l\'écran', await p.evaluate(() => { const r = $('etoiles').getBoundingClientRect(); return r.top >= 0 && r.bottom <= innerHeight && $('globale').getBoundingClientRect().top >= 0 }))
    await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor(); await pause(700); await p.reload(); await p.locator('#accueil:visible .carte').first().waitFor(); await pause(500); vrai('fermée depuis la liste, elle s\'ouvre sur la liste', await p.evaluate(() => !cur))
    await p.locator('.carte', { hasText: noms[1] }).click(); await ouverte(noms[1]); await pause(700); await p.close(); fs.unlinkSync(R + '/' + noms[1]); p = await page(); await p.goto(url); await p.locator('#accueil:visible .carte').first().waitFor(); await pause(500); vrai('rendu disparu entre-temps : la liste, sans message d\'erreur', await p.evaluate(() => !cur && $('toast').hidden))
    vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
  } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
