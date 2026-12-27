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
    p = await b.newPage({ viewport: { width: 1600, height: 860 } }); p.setDefaultTimeout(8000); p.on('pageerror', e => erreurs.push(e.message)); await p.goto(dit.split('\n')[0])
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
    vrai('ni coche ni « Jeter » : il n\'y a plus de fichier', await cas('ancienne B').locator('.coche').count() === 0 && await cas('ancienne B').locator('.jeter').innerText() === 'Retirer')
    await cas('ancienne B').locator('.carte').click(); await p.locator('#toast:visible').waitFor(); const t = await p.locator('#toast').innerText(); vrai('cliquée, elle dit où sont ses notes : ' + t.slice(0, 160), t.includes(N + '/ancienne B'))
    await p.screenshot({ path: travail + '/garder_2.png', fullPage: true })
    fs.mkdirSync(R + '/Rangé'); fs.renameSync(maison + '/Ailleurs/ancienne B.mp4', R + '/Rangé/ancienne B.mp4'); await p.reload(); await p.locator('.carte').first().waitFor()
    vrai('vidéo revenue, même dans un autre dossier : tout revient', await la('ancienne B') && !(await cas('ancienne B').innerText()).includes('introuvable'))
    // jetée depuis l'app, ou retirée à la main : elle ne revient pas hanter la liste, ses notes restent
    await cas('ancienne A').hover(); await cas('ancienne A').locator('.jeter').click(); await cas('ancienne A').locator('.oui').click(); await cas('ancienne A').waitFor({ state: 'detached' })
    fs.rmSync(R + '/ancienne C.mp4'); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('jetée depuis l\'app : partie de la liste pour de bon', await cas('ancienne A').count() === 0 && await cas('ancienne C').count() === 1)
    await cas('ancienne C').hover(); await cas('ancienne C').locator('.jeter').click(); await cas('ancienne C').waitFor({ state: 'detached' }); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('retirée : elle ne revient pas', await cas('ancienne C').count() === 0)
    poser('ancienne C.mp4', 1); await p.reload(); await p.locator('.carte').first().waitFor(); vrai('son fichier revient : elle aussi', await la('ancienne C'))
    vrai('une vidéo loin dans la liste se dessine quand on y arrive', await (async () => { await cas('ancienne B').scrollIntoViewIfNeeded(); await p.waitForFunction(() => [...document.querySelectorAll('.case')].find(c => c.innerText.includes('ancienne B')).querySelector('video').readyState >= 2); return true })())
    vrai('les notes n\'ont pas changé d\'un octet', lus() === avant); vrai('aucune erreur dans la page' + erreurs.join(' | '), !erreurs.length)
    if (rates) throw new Error(rates + ' points à revoir')
  } catch (e) { try { await p.screenshot({ path: travail + '/garder_echec.png' }) } catch { } ; throw new Error(e.message + ' ; page : ' + erreurs.join(' | ')) } finally { await b.close(); srv.kill() }
})().catch(e => { console.log('RATÉ : ' + e.message.split('\n').slice(0, 5).join('\n')); process.exit(1) })
