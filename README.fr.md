# Render Notes

**Arrête d'écrire « le truc à gauche, vers la seconde 3, est bizarre ».**
Mets en pause, entoure, dis ce qui ne va pas. Ton assistant IA reçoit l'image exacte, l'endroit exact et tes mots exacts.

[English](README.md)

![Une note sur une image : l'endroit est entouré, le commentaire est à côté, des étoiles notent le plan entier](docs/note.jpg)

### [⬇ Télécharger pour Windows](../../releases/latest)

Gratuit, code ouvert, sans compte. Rien ne sort de ton PC.

## Ce que ça change

**Des notes dont une machine peut se servir.** Chaque note garde le numéro de l'image, le temps, la position en pixels, l'image annotée, un détail net et ton texte, dans un simple `NOTES.md`. Dis « lis mes notes » à Claude, ou à tout assistant qui sait lire un dossier : il sait précisément quoi corriger.

**Des tracés qui se corrigent.** Entoure à la main, comme sur du papier. Mauvais endroit ? Glisse le numéro, ou le point lui-même, ailleurs ; une flèche s'étire par ses deux bouts. Mauvaise image du film ? Glisse le numéro sur la barre de temps. Les images et le texte pour Claude suivent. *En arrière* annule le dernier geste, *Effacer* enlève le tracé sur lequel tu as cliqué, même sur une note déjà ajoutée.

**Il garde aussi ce qui est bon.** Pose un In et un Out, clique *Parfait* : ce passage est marqué « à garder tel quel ». Fini de réparer une chose en perdant l'autre.

**Les faux raccords, côte à côte.** Fige une image d'un plan, ouvre l'autre, entoure ce qui ne colle pas, coche la raison : lumière, costume, regard, saut d'axe.

![Deux plans comparés côte à côte, avec les raisons cochées](docs/continuity.jpg)

**Ton goût, en étoiles.** Est-ce bien ce que tu avais demandé ? Lumière, qualité graphique, rendu du décor, fidélité des objets et du décor, mise en scène, jeu d'acteur, fidélité du comédien, cohérence et logique, physique. Note ce qui compte, laisse le reste, tu as une note globale. Avec le temps, tes notes disent ce que tu aimes.

**On garde, on garde pas, on refait.** Un clic par prise. De retour à la liste, les prises gardées sont cerclées de vert, les refusées de rouge, celles à refaire d'orange, chacune avec sa note globale et sa définition. Clic droit sur une prise pour copier sa note, clic droit sur une autre pour la coller. La même prise en 480p, 1080p et 4K ? Notes-en une : l'app compare les images, pas le nom des fichiers, et reporte la note sur les autres. Quand elle n'est pas sûre, elle demande. En haut de la liste, coche ce que tu veux voir : gardées, refusées, à refaire, à décider, 480p, 720p, 1080p, 4K. *Meilleures notes* classe tes prises par les critères que tu coches, un ou plusieurs, la mieux notée d'abord. Ton assistant lit la même décision.

**Des prises bien rangées.** Coche une prise pour ouvrir son dossier dans l'Explorateur, ou pour lui donner un nom qui parle : ses notes, ses étoiles et ta décision suivent, et l'ancien nom reste écrit dans les notes. Coche les mauvaises et jette-les ensemble : elles vont à la Corbeille, et l'app te prévient si un de tes documents s'en sert encore.

![Plusieurs prises cochées, prêtes à être jetées ensemble](docs/takes.jpg)

Avance image par image, zoom à 100 %, flèches, dictée avec Windows + H, enregistrement automatique, et l'app se rouvre là où tu en étais. Réduite, elle lâche tes vidéos et s'endort ; elle se réveille sur la même image. Elle s'ouvre en anglais : *Settings*, puis *Français*.

## Installer

1. [Télécharge le zip](../../releases/latest) (`RenderNotes-….zip`), puis clic droit dessus et **Extraire tout**.
2. Double-clique **Install Render Notes**.
3. Windows demande une fois la permission. Dis oui : l'app s'ouvre.

Si Windows affiche « Windows a protégé votre ordinateur », clique *Informations complémentaires*, puis *Exécuter quand même*. Il le dit de toute app dont il ne connaît pas encore l'éditeur, et celle-ci est jeune. Tu peux d'abord [vérifier le téléchargement](README.md#check-it-yourself).

Il faut Windows 10 64 bits (version 2004 ou plus récente) ou Windows 11. Pour désinstaller : menu Démarrer, clic droit sur Render Notes, *Désinstaller*. Tes notes restent dans ton dossier.

## Pourquoi tu peux lui faire confiance

- **Elle ne peut pas aller sur Internet.** L'app tourne enfermée par Windows et ne demande aucune permission, pas même Internet. C'est Windows qui bloque le reste.
- **Elle ne voit que les dossiers que tu lui donnes**, dans la fenêtre de Windows, et ce qu'ils contiennent. Ni tes documents, ni ton bureau. Change ou retire un dossier dans *Réglages* : ses prises quittent la liste, leurs notes restent.
- **L'installation ne laisse rien derrière elle.** Windows n'installe que des apps signées par un certificat qu'il connaît. Le [script](installer/install.ps1), court et commenté, lui fait accepter celui-ci le temps de l'installation, puis le retire. La clé qui signe est détruite après chaque construction : personne ne peut s'en resservir.
- **Tu reçois ce que tu vois ici.** GitHub construit chaque version à partir de ce code, l'installe sur un Windows neuf, l'ouvre, et ne la publie qu'ensuite.

## Bon à savoir

- Vidéos : mp4, mov, m4v, webm, mkv, en H.264 ou VP9. Images : png, jpg, webp. Les codecs de montage comme ProRes ne se lisent pas.
- Les notes vont dans un dossier `NOTES_RENDUS`, dans le dossier que tu as choisi. `INDEX.md` les liste, la plus récente en premier.
- Dans un MP4 « fragmenté », un saut peut tomber à une ou deux images près.
- Une fois ajouté, un raccord garde ses tracés : pour les changer, supprime la note et refais-la.

## Licence

[GPL 3.0](LICENSE) : utilise-la, étudie-la, modifie-la, partage-la. Qui distribue une version modifiée laisse son code ouvert aussi. Les idées et les bugs sont les bienvenus dans les *issues*.

Fait par [MMMprod](https://www.youtube.com/@mmmprod). Les images de cette page montrent des extraits de *Sintel*, © Blender Foundation, [durian.blender.org](https://durian.blender.org), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) ; les commentaires dessus sont des exemples.
