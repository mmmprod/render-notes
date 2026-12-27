// Le travail d'une personne sur trois rendus, joué dans la page elle-même. Le même texte est joué dans la 1.5
// et dans la nouvelle app : leurs dossiers de notes doivent ensuite être les mêmes, à l'octet près.
// Il passe par les boutons, la souris et le clavier de la page. Il rend ce qu'il a vu, pour comparer aussi l'écran.
async ({ video, autre, fixe }) => {
  const vu = [], dit = (quoi, v) => vu.push(quoi + ' : ' + v)
  const pause = t => new Promise(f => setTimeout(f, t))
  const attendre = async (quoi, f, ms = 20000) => { const fin = performance.now() + ms; while (!f()) { if (performance.now() > fin) throw new Error('attendu en vain : ' + quoi + (toast() ? ' (message : ' + toast() + ')' : '')); await pause(20) } }
  const toast = () => $('toast').hidden ? '' : $('toast').textContent
  const clic = e => { if (typeof e === 'string') e = $(e); if (!e || e.disabled || e.hidden) throw new Error('bouton absent ou éteint : ' + (e && (e.id || e.textContent))); e.click() }
  const cartes = () => [...document.querySelectorAll('.carte')].map(c => c.querySelector('b').textContent)
  const calme = async () => { await pause(400); await flush(); await attendre('images écrites', () => !enCours && !saveT); await flush() }
  const ouvre = async nom => { await attendre(nom + ' dans la liste', () => cartes().includes(nom)); clic([...document.querySelectorAll('.carte')].find(c => c.querySelector('b').textContent === nom))
    await attendre(nom + ' ouvert', () => cur && document.title === nom && !$('salle').hidden && el && !$('attente').textContent); await pose(); await pause(300) }
  const rentrer = async () => { await calme(); clic('retour'); await attendre('liste', () => !$('accueil').hidden && document.querySelector('.carte')); await pause(1100) } // une seconde entre deux rendus : l'index les range par heure
  const va = async n => { aller(n - 1); await pose(); await pause(60); if (ici() !== n - 1) throw new Error('image ' + (ici() + 1) + ' au lieu de ' + n) }
  const souris = (type, c, u, v, plus) => { const b = place(c), r = scene.getBoundingClientRect(); scene.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: 1, isPrimary: true, button: 0, buttons: type === 'pointerup' ? 0 : 1, clientX: r.left + b.x + u * b.w, clientY: r.top + b.y + v * b.h, ...plus })) }
  scene.setPointerCapture = () => { } // la souris jouée d'ici n'est pas une vraie souris pour le navigateur
  const geste = async (c, points) => { souris('pointerdown', c, ...points[0]); for (const p of points.slice(1)) { souris('pointermove', c, ...p); await pause(8) } souris('pointerup', c, ...points[points.length - 1]); await pause(40) }
  const entourer = (c, x, y, l, h) => geste(c, Array.from({ length: 33 }, (_, i) => { const a = i / 32 * 2 * Math.PI; return [x + l * Math.cos(a), y + h * Math.sin(a)] }))
  const ecrit = (e, t) => { if (typeof e === 'string') e = $(e); e.focus(); e.value = t; e.dispatchEvent(new Event('input', { bubbles: true })) }
  const touche = (e, key, plus) => e.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...plus }))
  const etoile = (k, n) => clic(document.querySelector(`.critere[data-k=${k}] button:nth-of-type(${n})`))
  const souci = t => clic([...$('soucis').children].find(b => b.textContent === t))
  const note = n => [...document.querySelectorAll('.note')].find(c => c.querySelector('.num').textContent === String(n))
  const textes = () => [...document.querySelectorAll('.note')].map(c => c.querySelector('.num').textContent + ' = ' + c.querySelector('.rang').innerText.replace(/\s+/g, ' ') + ' | ' + c.querySelector('textarea').value).join(' // ')

  // Les barres des deux versions n'ont pas les mêmes boutons : à taille imposée, l'image est la même, et la souris tombe au même point.
  if (typeof CRAYON !== 'undefined') CRAYON = '#ffd21f' // la couleur du tracé de la 1.5 : tout le reste se compare à l'octet
  const barres = document.createElement('style'); barres.textContent = '#salle{grid-template:54px minmax(0,1fr) 140px/minmax(0,1fr) 390px!important}#scene{margin:0!important}#bas{overflow:hidden}'; document.head.append(barres)
  // ---- premier rendu : la vidéo d'une minute
  await ouvre(video); dit('infos', $('infos').textContent); dit('temps', $('temps').textContent)
  await va(84); await entourer(2, .31, .42, .08, .11); ecrit('texte', 'La main est coupée, « été » 👁 <b>&"\\ deux lignes :\nl\'œil\u2028fixe\ttab'); dit('quand', $('quand').textContent)
  await va(120); clic($('out') || 'jusqua'); dit('quand', $('quand').textContent); clic('ajouter'); await calme()
  await va(700); outil('fleche'); await geste(2, [[.2, .8], [.35, .6], [.512345, .333333]]); outil('trace'); ecrit('texte', 'La flèche : ça part dans le mauvais sens.'); touche($('texte'), 'Enter'); await calme()
  await va(2); await geste(2, [[.75, .25]]); clic('ajouter'); await calme()
  await va(1440); ecrit('texte', '   Rien à entourer, dernière image   '); clic('ajouter'); await calme()
  dit('après quatre notes', textes())
  // deux traits dans la même note, puis Ctrl + Z du second
  await va(300); await entourer(2, .7, .3, .05, .05); await entourer(2, .2, .2, .02, .02); $('texte').blur(); touche(document.body, 'z', { ctrlKey: true }); await geste(2, [[0, 0], [.1, .1], [1, 1]]); ecrit('texte', 'coin à coin'); clic('ajouter'); await calme()
  // raccord dans la même vidéo
  await va(500); $('texte').blur(); touche(document.body, 'r'); await attendre('raccord', () => coupe() && !bascule); await va(640); await entourer(1, .4, .5, .1, .1); await entourer(2, .45, .5, .1, .1); souci('Lumière'); souci('Il manque'); souci('Faux raccord dans l\'axe'); ecrit('texte', 'le verre a disparu'); dit('raccord', $('plan1').textContent + ' | ' + $('plan2').textContent); clic('ajouter'); await calme()
  // supprimer, corriger
  clic(note(2).querySelector('.oter')); clic(note(2).querySelector('.oter')); await calme()
  ecrit(note(1).querySelector('textarea'), 'Texte corrigé après coup.'); note(1).querySelector('textarea').blur(); await calme()
  // le rendu entier
  etoile('lumiere', 5); etoile('qualite', 4); etoile('jeu', 3); etoile('scene', 2); etoile('scene', 2); etoile('physique', 5); dit('globale', $('globale').textContent)
  $('genre').value = 'Animé, 3D peinte'; $('genre').dispatchEvent(new Event('input', { bubbles: true })); ecrit('raison', ' La peur se lit.\nLa luge flotte. '); $('raison').blur(); await calme()
  // un brouillon laissé en route
  await va(900); await entourer(2, .5, .5, .2, .2); ecrit('texte', 'pas fini'); await calme(); dit('notes', textes())
  await rentrer(); dit('liste', cartes().join(', ')); dit('vues', document.querySelectorAll('.carte.vu').length); dit('nombre', [...document.querySelectorAll('.nb')].map(x => x.textContent).join(', '))

  // ---- deuxième rendu : raccord commencé dans une vidéo, fini dans l'autre
  await ouvre(autre); dit('infos', $('infos').textContent)
  await va(10); clic('raccord'); await attendre('raccord', () => coupe() && !bascule); await entourer(1, .3, .3, .1, .1); await rentrer(); dit('garde', $('garde').textContent)
  await ouvre(video); await attendre('le plan 1 a suivi', () => coupe() && $('plan1').textContent.includes(autre)); dit('plans', $('plan1').textContent + ' | ' + $('plan2').textContent)
  await va(1000); await entourer(2, .6, .6, .1, .1); souci('Costume'); clic('ajouter'); await calme(); dit('notes', textes()); await rentrer()
  await ouvre(autre); dit('le raccord est parti', String(cur.doc.draft)); await va(300); await entourer(2, .5, .3, .3, .2); clic('ajouter'); await rentrer()

  // ---- troisième rendu : une image fixe
  await ouvre(fixe); dit('infos', $('infos').textContent); await entourer(2, .5, .5, .3, .1); ecrit('texte', 'trop sombre'); clic('ajouter'); etoile('coherence', 1); await rentrer()

  // ---- tout se retrouve
  await ouvre(video); dit('rouvert', textes()); dit('globale', $('globale').textContent); dit('texte pour Claude', cur.text.replace(/\d{4}-\d\d-\d\d \d\d:\d\d:\d\d/g, 'DATE').replace(/Qualité graphique|Cohérence et logique|- (?:Fidèle à ma demande|Rendu du décor|Fidélité objets et décor|Fidélité du comédien) : n\/a(?:\n|\\n)/g, m => m[0] === 'Q' ? 'Qualité du rendu' : m[0] === 'C' ? 'Cohérence' : '')); await rentrer()
  const pli = [...document.querySelectorAll('.pli')].find(b => b.textContent.startsWith('Dernières images')); clic(pli); await pause(300); dit('images repliées', pli.getAttribute('aria-expanded'))
  dit('réglage gardé', JSON.stringify((await api('/api/settings')).folded))
  barres.remove()
  return vu
}
