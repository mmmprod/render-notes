// Ici, sous Linux et sans frais : un rendu noté reste sur l'accueil, même ancien, même après une réouverture ou une mise à jour, même si sa vidéo n'est plus là.
// Usage : node garder.js <serveur d'essai du noyau> <dossier des vidéos> <dossier de travail>
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), { spawn } = require('child_process')
const [noyau, videos, travail] = process.argv.slice(2).map(p => path.resolve(p))
const maison = travail + '/maison', R = maison + '/Rendus', N = R + '/NOTES_RENDUS', pause = t => new Promise(f => setTimeout(f, t))
let rates = 0; const vrai = (q, b) => { if (!b) rates++; console.log((b ? 'OK  ' : 'NON ') + q) }

;(async () => {
  setTimeout(() => { console.log('ARRÊT : rien de fini en 100 secondes'); process.exit(1) }, 1e5).unref()
  fs.rmSync(maison, { recursive: true, force: true }); fs.mkdirSync(R, { recursive: true })
  const poser = (n, i) => { fs.copyFileSync(videos + '/essai deux, été.mp4', R + '/' + n); fs.utimesSync(R + '/' + n, 1.79e9 - i * 60, 1.79e9 - i * 60) }
  for (let i = 0; i < 30; i++) poser('neuve ' + String(i).padStart(2, '0') + '.mp4', i)
  for (const [i, n] of ['ancienne A.mp4', 'ancienne B.mp4', 'ancienne C.mp4', 'jamais notée.mp4'].entries()) poser(n, 100 + i)
  let srv, p; const b = await chromium.launch({ args: ['--autoplay-policy=no-user-gesture-required'] }), erreurs = []
  const lancer = async () => {
    srv = spawn(noyau, [], { env: { ...process.env, HOME: maison, ANNOTER_DONNES: R, ANNOTER_FOLDER: R, ANNOTER_BIN: maison + '/Corbeille' } }); let dit = ''; srv.stdout.on('data', d => dit += d)
    for (let i = 0; i < 100 && !dit.includes('\n'); i++) await pause(50)
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0]); await p.evaluate(() => api('/api/settings', { same: false })) /* ses vidéos sont des copies d'une même : meme.js s'occupe de la reprise */
  }
  const cas = n => p.locator('.case', { has: p.locator('.carte b', { hasText: n }) }), calme = () => p.evaluate(async () => { await new Promise(f => setTimeout(f, 450)); await flush() })
  try {
    await lancer(); await p.getByRole('button', { name: 'Choisir mon dossier' }).click(); await p.locator('.carte').first().waitFor()
    vrai('sans note, seules les 24 dernières se montrent', await p.locator('.carte').count() === 24 && await cas('ancienne').count() === 0)
    for (const [n, etoiles] of [['ancienne A.mp4', 4], ['ancienne B.mp4', 2], ['ancienne C.mp4', 5]]) {
      await p.evaluate(f => ouvrir({ path: f }), R + '/' + n); await p.waitForFunction(n => cur && document.title === n && el && !$('attente').textContent, n)
      await p.locator('.critere[data-k=lumiere] button').nth(etoiles - 1).click(); await calme(); await p.locator('#retour').click(); await p.locator('#accueil:visible .carte').first().waitFor()
    }
    const lus = () => ['A', 'B', 'C'].map(x => fs.readFileSync(N + '/ancienne ' + x + '/notes.json', 'utf8')).join('\n'), avant = lus()
    // fermée, rouverte : ce que fait aussi une mise à jour
    await p.close(); srv.kill(); await pause(300); await lancer(); await p.locator('.carte').first().waitFor()
    const la = async n => await cas(n).count() === 1 && (await cas(n).locator('.avis').innerText()).startsWith('★')
    vrai('rouverte : les trois rendus notés sont là, avec leur note', await la('ancienne A') && await la('ancienne B') && await la('ancienne C')); vrai('celle qui n\'est pas notée attend derrière « Voir plus »', await cas('jamais notée').count() === 0)
    vrai('toujours de la plus récente à la plus ancienne', (await p.locator('.carte b').allInnerTexts()).slice(-3).join() === 'ancienne A.mp4,ancienne B.mp4,ancienne C.mp4')
    vrai('le titre dit combien sont notées', (await p.locator('.pli small').first().innerText()) === '34, dont 3 notées')
    await p.screenshot({ path: travail + '/garder_1.png', fullPage: true })
    await p.locator('.plus').first().click(); await cas('jamais notée').waitFor(); vrai('« Voir plus » montre le reste, sans doublon', await p.locator('.carte').count() === 34)
    // sa vidéo a été effacée ou rangée ailleurs : ses notes se voient encore, et reviennent avec elle
    fs.mkdirSync(maison + '/Ailleurs'); fs.renameSync(R + '/ancienne B.mp4', maison + '/Ailleurs/ancienne B.mp4'); await p.reload(); await p.locator('.carte').first().waitFor()
    vrai('vidéo partie : le rendu noté est encore là', await la('ancienne B')); vrai('et c\'est dit', (await cas('ancienne B').innerText().catch(() => '')).includes('Vidéo introuvable'))
    if (rates) throw new Error('des rendus notés ont disparu de l\'accueil')
    vrai('la liste se relit et se coche sans erreur', await p.evaluate(async () => { vus = ''; await lister(); peindre(); return true }).catch(() => false))
    vrai('ni coche ni « Jeter » : il n\'y a plus de fichier', await cas('ancienne B').locator('.coche').count() === 0 && await cas('ancienne B').locator('.jeter').innerText() === 'Retirer')
    await cas('ancienne B').locator('.carte').click(); await p.locator('#toast:visible').waitFor(); const mot = await p.locator('#toast').innerText(); vrai('cliquée, elle dit où sont ses notes', mot.includes(N + '/ancienne B'))
    await p.screenshot({ path: travail + '/garder_2.png', fullPage: true })
    fs.mkdirSync(R + '/Rangé'); fs.renameSync(maison + '/Ailleurs/ancienne B.mp4', R + '/Rangé/ancienne B.mp4'); await p.reload(); await p.locator('.carte').first().waitFor()
    vrai('vidéo revenue, même dans un autre dossier : tout revient', await la('ancienne B') && !(await cas('ancienne B').innerText()).includes('introuvable'))
    // jetée depuis l'app, ou retirée à la main : elle ne revient pas hanter la liste, ses notes restent
    await cas('ancienne A').hover(); await cas('ancienne A').locator('.jeter').click(); await cas('ancienne A').locator('.oui').click(); await cas('ancienne A').waitFor({ state: 'detached' })
    fs.rmSync(R + '/ancienne C.mp4'); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('jetée depuis l\'app : partie de la liste pour de bon', await cas('ancienne A').count() === 0 && await cas('ancienne C').count() === 1)
    await cas('ancienne C').hover(); await cas('ancienne C').locator('.jeter').click(); await cas('ancienne C').waitFor({ state: 'detached' }); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('retirée : elle ne revient pas', await cas('ancienne C').count() === 0)
    poser('ancienne C.mp4', 1); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('son fichier revient : elle aussi', await la('ancienne C'))
    await cas('ancienne B').scrollIntoViewIfNeeded(); await p.waitForFunction(() => { const m = [...document.querySelectorAll('.case')].find(c => c.innerText.includes('ancienne B')).querySelector('.vue img'); return m && m.naturalWidth > 0 }); vrai('une vidéo loin dans la liste se dessine quand on y arrive', true)
    // les vignettes sont gardées : au retour d'un rendu, et après une réouverture, aucune vidéo n'est rouverte
    await p.waitForFunction(() => document.querySelectorAll('#recents .case:nth-child(-n+24) video, #recents video[src]').length === 0); const V = maison + '/.cache/essai/vignettes', gardees = fs.readdirSync(V).length; vrai('une image gardée par vidéo dessinée, dans le coin privé de l\'app : ' + gardees, gardees >= 24)
    const demandes = []; p.on('request', r => demandes.push(new URL(r.url()).pathname)); await p.reload(); await p.locator('.carte').first().waitFor(); await p.waitForFunction(() => [...document.querySelectorAll('#recents .vue>[src]')].slice(0, 12).every(m => m.tagName === 'IMG' && m.complete && m.naturalWidth)); vrai('rouverte : toutes les vignettes viennent des images gardées', !demandes.some(d => d.startsWith('/media/')))
    const n1 = p.locator('.carte').nth(1); await p.screenshot({ path: travail + '/garder_3.png' }); demandes.length = 0; await n1.click(); await p.waitForFunction(() => cur && el && !$('attente').textContent); const t = await p.evaluate(async () => { const t0 = performance.now(); $('retour').click(); while ($('accueil').hidden || liste || ![...document.querySelectorAll('#recents .vue>[src]')].slice(0, 12).every(m => m.complete && m.naturalWidth)) await new Promise(f => setTimeout(f, 5)); return performance.now() - t0 }); vrai('retour à la liste, images là, en ' + Math.round(t) + ' ms', t < 1000)
    const noires = () => p.evaluate(async () => { const n = []; for (const m of document.querySelectorAll('#recents .grille:first-of-type .vue img[src^="/vignette/"]')) { await m.decode(); const c = document.createElement('canvas'), g = c.getContext('2d'); c.width = c.height = 32; g.drawImage(m, 0, 0, 32, 32); if (!g.getImageData(0, 0, 32, 32).data.some((v, i) => i % 4 < 3 && v > 60)) n.push(m.closest('.case').querySelector('b').textContent) } return n })
    const n0 = await noires(); vrai('aucune image gardée n\'est noire' + (n0.length ? ' : ' + n0.join(', ') : ''), !n0.length)
    // la définition, sur chaque vignette : les vraies dimensions du fichier, debout, carré ou large compris
    const lues = await p.evaluate(() => [[854, 480], [848, 480], [480, 848], [864, 496], [992, 432], [640, 640], [1280, 720], [720, 1280], [1112, 834], [1470, 630], [960, 960], [1920, 1080], [1080, 1920], [1920, 804], [1080, 1080], [1440, 1440], [1664, 1248], [2206, 946], [2560, 1440], [3840, 2160], [2160, 3840], [4096, 1716], [640, 360]].map(([l, h]) => definition(l, h)).join())
    vrai('définition juste dans tous les formats', lues === '480p,480p,480p,480p,480p,480p,720p,720p,720p,720p,720p,1080p,1080p,1080p,1080p,1080p,1080p,1080p,1440p,4K,4K,4K,360p')
    const def = () => p.evaluate(() => [...document.querySelectorAll('#recents .grille')[0].children].slice(0, 12).map(c => { const d = c.querySelector('.def'); return d ? d.textContent + ' ' + d.title : '?' })), vraie = await p.evaluate(async id => { const v = document.createElement('video'); v.src = '/media/' + id; await new Promise(f => v.onloadedmetadata = f); return definition(v.videoWidth, v.videoHeight) + ' ' + v.videoWidth + ' × ' + v.videoHeight }, await p.locator('.case').first().getAttribute('data-id'))
    const d0 = await def(); vrai('écrite sur chaque vidéo, dimensions au survol : ' + d0[0], d0[0] === vraie && !d0.includes('?')); demandes.length = 0; await p.reload(); await p.locator('.carte').first().waitFor(); vrai('là dès l\'ouverture, sans rouvrir une vidéo', JSON.stringify(await def()) === JSON.stringify(d0) && !demandes.some(d => d.startsWith('/media/')))
    // une vidéo refaite sous le même nom : son image se refait, l'ancienne s'en va
    fs.copyFileSync(videos + '/essai une minute.mp4', R + '/neuve 03.mp4'); await p.reload(); await p.locator('.carte').first().waitFor(); await p.waitForFunction(() => document.querySelectorAll('#recents .case:nth-child(-n+24) video, #recents video[src]').length === 0 && document.querySelectorAll('#recents .vue img').length > 20); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('vidéo remplacée : son image se refait, l\'ancienne s\'en va', fs.readdirSync(V).length <= gardees + 1)
    vrai('les notes n\'ont pas changé d\'un octet', lus() === avant); vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
    if (rates) throw new Error(rates + ' points à revoir')
  } catch (e) { try { await p.screenshot({ path: travail + '/garder_echec.png' }) } catch { } ; throw new Error(e.message + ' ; page : ' + erreurs.join(' | ')) } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
