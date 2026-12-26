// Un tour de vrai travail, une trentaine de secondes : ouvrir un rendu, le lire, avancer image par image, noter, comparer deux plans,
// tout supprimer, revenir à la liste. Joué en boucle, il ne doit faire grossir ni l'app ni son écran web.
async nom => {
  const debut = performance.now(), pause = t => new Promise(f => setTimeout(f, t))
  const attendre = async (quoi, f, ms = 30000) => { const fin = performance.now() + ms; while (!f()) { if (performance.now() > fin) throw new Error('attendu en vain : ' + quoi); await pause(20) } }
  const calme = async () => { await pause(400); await flush(); await attendre('notes écrites', () => !enCours && !saveT) }
  const souris = (type, c, u, v) => { const b = place(c), r = scene.getBoundingClientRect(); scene.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: 1, isPrimary: true, button: 0, buttons: type === 'pointerup' ? 0 : 1, clientX: r.left + b.x + u * b.w, clientY: r.top + b.y + v * b.h })) }
  const entourer = async (c, x, y) => { souris('pointerdown', c, x + .1, y); for (let i = 1; i <= 24; i++) { const a = i / 12 * Math.PI; souris('pointermove', c, x + .1 * Math.cos(a), y + .1 * Math.sin(a)); await pause(8) } souris('pointerup', c, x + .1, y); await pause(40) }
  const ecrit = t => { $('texte').value = t; $('texte').dispatchEvent(new Event('input', { bubbles: true })) }
  const va = async i => { aller(i); await pose(); await pause(60) }
  const lireUnPeu = async t => { $('lire').click(); await attendre('lecture', () => playing); await pause(t); if (playing) $('lire').click(); await pose() }
  scene.setPointerCapture = () => { }

  vus = ''; await lister(); await attendre(nom + ' dans la liste', () => [...document.querySelectorAll('.carte b')].some(b => b.textContent === nom))
  ;[...document.querySelectorAll('.carte')].find(c => c.querySelector('b').textContent === nom).click()
  await attendre(nom + ' ouvert', () => cur && document.title === nom && !$('salle').hidden && el && !$('attente').textContent); await pose()
  await lireUnPeu(8000)
  for (let i = 0; i < 24; i++) { $('p1').click(); await pose(); await pause(50) }
  for (let i = 0; i < 12; i++) { $('m1').click(); await pose(); await pause(50) }
  await va(pts.length >> 1); await entourer(2, .4, .4); ecrit('note du tour'); $('ajouter').click(); await calme()
  $('raccord').click(); await attendre('raccord', () => coupe() && !bascule); await va((pts.length >> 1) + 30); await entourer(1, .5, .5); await entourer(2, .5, .5); $('soucis').children[0].click(); $('ajouter').click(); await calme()
  await va(0); await lireUnPeu(3000)
  while (document.querySelector('.note')) { const n = document.querySelectorAll('.note').length, b = document.querySelector('.note .oter'); b.click(); b.click(); await attendre('note supprimée', () => document.querySelectorAll('.note').length < n); await calme() }
  await attendre('trente secondes', () => performance.now() - debut > 27000)
  $('retour').click(); await attendre('liste', () => !$('accueil').hidden && document.querySelector('.carte')); await pause(2000)
}
