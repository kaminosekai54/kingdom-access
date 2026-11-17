# Kingdom Access

Un mod qui rend **Kingdom Two Crowns** jouable par les personnes aveugles et malvoyantes.
Il parle à travers votre lecteur d'écran (NVDA, JAWS et d'autres), lit les menus, décrit le
monde autour de vous, permet de parcourir l'île et de marcher vers n'importe quel élément, et
vous prévient par des sons quand le danger approche.

*[English version](README.md)*

> État : **bêta (0.13.0)**. Développé et testé par un joueur aveugle avec NVDA sous Windows, sur la
> version Steam du jeu, surtout dans la campagne des Terres du Nord. Retours et signalements de
> bugs bienvenus.

---

## Ce que fait le mod

**Parole**
- Parle à travers votre lecteur d'écran grâce à Tolk (NVDA, JAWS, SuperNova, ZoomText...), avec
  la voix Windows en secours. Le braille passe par votre lecteur d'écran.
- Suit automatiquement la langue du jeu, y compris quand vous la changez dans les options.
  Les 11 langues du jeu sont incluses : anglais, français, allemand, espagnol, italien, portugais,
  russe, japonais, coréen, chinois simplifié et traditionnel (voir [Langues](#langues)).
- Historique des 50 derniers messages (répéter, précédent, suivant).
- Clavier et manette : chaque raccourci existe sur les deux, et tous sont réglables.

**Menus et écrans**
- Menus standard : élément sélectionné, son type (case à cocher, curseur), son état, sa position
  (« 2 sur 5 ») et le texte des fenêtres qui s'ouvrent. Les boutons sans texte ont un nom.
- Écran de nouvelle partie (monde, difficulté, monarque), carte et chronologie (y compris la carte du
  monde de Call of Olympus : oracle, temples, îles de quête, mont Olympe, et ce qui les débloque), éditeur de blason
  (description de chaque fond et emblème, noms des couleurs), résumé de fin d'île (lu en entier,
  puis parcourable ligne par ligne).
- Sur la carte du monde de l'Olympe, les flèches vont d'une île à l'autre (chaque île dit où mène
  chaque flèche), Entrée montre une île, Entrée à nouveau y navigue, Gauche ou Échap revient, F2
  liste toutes les îles.
- Tutoriel : chaque consigne dit quoi faire, où, et quelles touches sont utiles à ce moment. F4
  répond à « que dois-je faire ? » à tout moment : but, direction, distance et touche à utiliser.
  Pour les débutants : une courte leçon avant la première étape (F4 la passe), une aide si on est
  bloqué et des repères de progression. Dans le menu F8, la section « Tutoriel » règle cette aide
  sur complète, courte ou désactivée, ou chaque partie séparément.
- Textes à l'écran (notifications, bulles d'information) : lus à leur apparition, et regroupables
  dans une liste parcourable.

**Autour de vous**
- L'objet sélectionné par le jeu (l'endroit où l'on paie) est annoncé avec son niveau (murs, tours,
  château), son prix, l'action (avec le niveau visé pour une amélioration) et ce qui manque : une
  condition (technologie de la pierre ou du fer, niveau du château, ermite, moment de la
  journée...) ou les pièces qui vous manquent. Passer sur un autre objet coupe l'annonce précédente.
- Au galop (le jeu ne sélectionne alors rien), chaque objet utile que vous croisez est annoncé :
  château, magasins, marchand, montures, statues, énigmes, portails, coffres, arbres de lisière...
- Entrée et sortie du royaume et des camps de vagabonds ; direction du camp de base à l'arrivée.
- Rapports à la demande : pièces et gemmes, jour, saison, heure et temps avant la nuit, monture,
  relique et capacités (avec ce qu'elles font), boussole et danger, recensement des troupes
  (avec les pièces portées).

**Trouver les choses**
- **Scanner** par catégories : constructible, améliorable, murs, tours, arbres, camps, troupes,
  magasins, bâtiments, montures, statues, personnages, trésors (coffres compris), voyage (bateau,
  quai), énigmes et reliques, grotte et bombe, ennemis, autres. Éléments triés par distance, avec
  leur côté et leur distance.
- **Radar** : l'objet intéressant le plus proche de chaque type, de chaque côté.
- **Marche et course automatiques** vers l'élément choisi, vers le château, vers votre couronne
  perdue, ou juste derrière le mur le plus éloigné d'un côté. Appuyer dans l'autre sens reprend
  la main.
- Par défaut, seul ce que vous avez déjà exploré est listé (réglable).

**Alertes**
- Ennemis qui approchent : trois paliers (20, 10 et 5 par défaut), chacun avec son son, joué dans
  l'oreille d'où vient l'ennemi, plus le nombre d'ennemis et la distance.
- Couronne perdue : alerte avec sa position, répétée jusqu'à ce que vous la récupériez ; une
  touche vous y fait courir.
- Aube, jour, soir et nuit : un son et une annonce.
- Un petit carillon quand l'objet devant vous peut être payé tout de suite.
- Journal du tutoriel (F6) : chaque étape du tutoriel avec quoi faire, si elle est faite et où elle se
  trouve ; Fin pour y marcher, Ctrl+B pour y poser une balise sonore.
- Balise sonore (Ctrl+B) sur n'importe quel élément choisi (scanner, radar, journal) : un bip vous y
  mène et s'arrête à l'arrivée.
- Balise du tutoriel : un bip vous mène au fantôme du tutoriel, plus rapide et plus fort en
  approchant, de son côté ; l'indice est lu quand vous êtes proche, puis « Vous y êtes » avec
  l'action à faire.

**Sons des objets**
- Chaque type d'objet a son propre son bref, joué quand le jeu le sélectionne : château, mur, tour,
  ferme, marchand, arbre, camp, personnage, statue, trésor, danger (portail, ennemi), bateau, énigme,
  bombe, autre bâtiment. Chaque magasin sonne comme ce qu'il vend (corde d'arc, marteau, lame, pique
  dégainée, bouclier, enclume, coup d'art martial, catapulte). Les montures jouent leur propre cri,
  pris dans le jeu. Le même son plus grave veut dire « à construire », plus aigu « à améliorer » :
  un seul son, sans suffixe.
- **Radar sonore** : joue le son de chaque objet autour de vous, du plus proche au plus lointain,
  l'un après l'autre. Plus l'objet est loin, plus le son est faible, et chaque son ne joue que dans
  l'oreille de son côté. Portée de 30, 50 ou 100, changée en jeu.
- **Légende des sons** : écoutez chaque son avec son nom.
- **Volumes** dans le menu F8, section « Alertes et sons » : un général, puis un pour les balises, les
  objets, le radar sonore, le carillon de paiement et les alertes.
- Le mod joue ses sons par sa propre sortie audio ([NAudio](https://github.com/naudio/NAudio), MIT) :
  le volume du jeu ne les baisse pas, et chaque son est placé exactement à gauche ou à droite.
- Les sons des objets viennent des ensembles CC0 de [Kenney](https://kenney.nl) (Impact Sounds, RPG
  Audio, Interface Sounds, Casino Audio). Chacun est un fichier de `BepInEx\plugins\KingdomAccess\Sounds\Earcons`
  (`castle.wav`, `wall.wav`...) : remplacez-le par n'importe quel fichier WAV 16 bits pour changer le son.
- Retour d'une capacité (objet de pouvoir, monarque, monture).

**Contenu des DLC**
- Énigmes des Terres du Nord : Heimdall (moment de la journée de chaque pilier, monture requise,
  cor), Thor (symbole actuel de chaque pilier, s'il est juste, combien sont justes), Hel (ce
  qu'attend chaque support), Loki (marche à suivre et risques). Les énigmes résolues sont annoncées.
- Ce que fait chaque relique et artefact (marteau de Thor, trophée de Hel, cor de Heimdall, bâton de
  Loki, bouclier d'Athéna, bâton d'Hermès, marteau d'Héphaïstos, arc d'Artémis), le pouvoir des
  monarques des Terres mortes, et la capacité spéciale de chaque monture (avec la touche qui la
  déclenche).
- Objets de Call of Olympus : oracle, chantier naval, bornes de frontière, montures à acheter ; noms
  distincts pour les parties du bateau (épave, construction, départ en mer, bateau).
- Expédition de la bombe vers la grotte des Greed : chaque étape est annoncée (escorte, entrée,
  traversée, gardien, détonation, sortie), et tant que vous êtes au-delà du portail de la falaise,
  le scanner et le radar ne montrent que cette zone. Dans la grotte, la balise du mod vous mène nid après nid jusqu'à la
  bombe, puis vers la sortie une fois la mèche allumée ; chaque nouvelle cible est annoncée. La description de la bombe donne sa position actuelle, puis celle du portail de la falaise.

## Ce que le mod ne fait pas (encore)

- **Un seul joueur.** Seul le joueur 1 est suivi. La coopération locale et en ligne n'est pas
  prise en charge, et la fenêtre d'invitation de Steam ne peut être lue par aucun mod.
- **Écrans pilotés à la souris** qui ne sont pas des menus standard : certains peuvent rester
  muets. Signalez-les.
- **L'Égypte (Pharaoh Lands)** : seuls les noms et la carte du monde sont couverts, pas ses énigmes ni ses quêtes.
- **L'Olympe (Call of Olympus)** n'est que partiellement couvert : ses énigmes et quêtes n'ont pas
  encore été testées, et plusieurs descriptions d'artefacts et de montures manquent volontairement
  (pas de source fiable).

> **Remarque :** toutes les fonctions du mod devraient marcher en multijoueur, sauf peut-être les
> interactions avec l'autre joueur (sa position, l'achat d'une nouvelle couronne). Ce n'est pas encore testé.

## Touches

Touches par défaut, toutes réglables (clavier et manette). Au clavier, elles évitent celles du
jeu : le joueur 1 utilise WASD, les flèches et Maj (Maj gauche déclenche aussi la capacité de la
monture, donc aucun raccourci du mod n'utilise Maj) ; le joueur 2 utilise G, H, J, K, L, I et Maj
droite (G et J lancent aussi l'écran partagé). **F1** en jeu donne la liste de vos raccourcis actuels.

### Clavier

| Touche | Action |
|---|---|
| F1 | Aide : liste des raccourcis, avec leurs boutons de manette |
| F8 | Menu de configuration : tous les réglages et raccourcis du mod, modifiables en jeu |
| F4 | Que dois-je faire ? But, direction et touche du tutoriel ; un deuxième appui aussitôt donne les détails (passe la leçon) |
| F11 / F9 / F10 | Répéter le dernier message / précédent / suivant dans l'historique |
| F2 | Relire l'écran (fenêtre et élément sélectionné ; résumé du blason) |
| F3 | Mettre tous les textes à l'écran dans une liste |
| O | Or et gemmes |
| T | Jour, saison, moment de la journée, temps avant la nuit ou l'aube |
| M | Monture : fatigue, capacité et ce qu'elle fait |
| R | Relique et capacités, avec ce qu'elles font |
| C | Boussole : direction, moment de la journée, danger, mur le plus proche |
| P | Population : recensement des troupes |
| V | Radar |
| X | Détail de l'objet devant vous |
| N | Radar sonore : le son de chaque objet autour de vous, de son côté |
| Ctrl+N | Portée du radar sonore : 30, 50 ou 100 |
| Alt+N | Légende des sons (Page haut / Page bas pour parcourir) |
| F6 | Journal du tutoriel : chaque étape, quoi faire, faite ou non, où elle se trouve |
| Ctrl+B | Balise sonore sur l'élément choisi de la dernière liste, ou l'objet devant vous (nouvel appui pour arrêter) |
| Alt+B | Désactiver ou réactiver toutes les balises, celle du tutoriel comprise |
| Origine / Ctrl+Origine | Scanner : catégorie suivante / précédente |
| Page haut / Page bas | Élément précédent / suivant de la dernière liste (scanner, radar, recensement, aide, résumé...) |
| E | Relire l'élément choisi avec sa distance à jour |
| Fin / Ctrl+Fin | Marcher / courir vers l'élément choisi (nouvel appui pour arrêter) |
| B | Courir à la base (château ou feu de camp) |
| Ctrl+C | Courir vers votre couronne perdue |
| Ctrl+Gauche / Ctrl+Droite | Courir juste derrière (à l'intérieur) le mur le plus éloigné de ce côté |
| Ctrl+F3 / Alt+F3 | Développement : écrire l'objet devant vous / toute l'île dans le journal |

### Manette

Disposition Xbox (PlayStation : A = Croix, B = Rond, X = Carré, Y = Triangle). Toute manette que
Windows ou Steam Input présente comme une manette Xbox fonctionne. Le mod utilise deux **couches** :
maintenez **LB** pour la navigation ou **RB** pour les rapports, puis appuyez sur un bouton. Tant
que LB ou RB est maintenu, le jeu ignore la manette : un raccourci du mod ne lâche jamais de pièce
et ne fait jamais bouger le monarque.

| LB maintenu + | Action | RB maintenu + | Action |
|---|---|---|---|
| Croix haut / bas | Catégorie précédente / suivante | A | Or et gemmes |
| Croix gauche / droite | Élément précédent / suivant | B | Monture |
| A | Marcher vers l'élément | X | Heure |
| RT | Courir vers l'élément | Y | Relique et capacités |
| LT | Courir à la base | Croix haut | Boussole |
| X | Relire l'élément | Croix bas | Recensement |
| Y | Radar | Croix gauche / droite | Derrière le mur de gauche / droite |
| B | Objet devant vous | Clic du stick droit | Courir vers la couronne perdue |
| Affichage | Répéter le dernier message | Affichage | Aide |
| Menu | Radar sonore | Menu | Portée du radar sonore |
| Clic du stick droit | Relire l'écran | Clic du stick gauche | Indice du tutoriel |
| Clic du stick gauche | Liste des textes à l'écran | LT / RT | Message précédent / suivant |

**Stick droit**, sans LB ni RB : **haut** pour l'heure, **bas** pour l'or et les gemmes, **gauche** pour le
recensement des troupes, **droite** pour la boussole et le danger, **clic** pour désactiver ou réactiver
les balises. Le jeu se sert de ce stick comme d'une copie du gauche, donc le mod le lui prend ; chaque
direction se change dans le menu F8, et le jeu récupère son stick si les cinq sont vides.

Les consignes nomment les boutons ou les touches de l'appareil que vous utilisez, et changent toutes seules.

Maintenez **LB et RB** ensemble, puis **Menu** pour le menu de configuration, **X** pour le journal du tutoriel, **Y** pour la balise sonore ou **B** pour désactiver ou réactiver toutes les balises.

## Installation

1. Fermez le jeu, puis téléchargez `KingdomAccess-Setup.exe` depuis la
   [dernière version publiée](https://github.com/kaminosekai54/kingdom-access/releases/latest) et ouvrez-le.
2. Le fichier n'est pas signé, donc Windows SmartScreen peut afficher un avertissement : choisissez
   « Informations complémentaires », puis « Exécuter quand même ».
3. Choisissez « Installer le mod ». L'installateur trouve le jeu et installe le mod avec la version de
   BepInEx qu'il lui faut (environ 41 Mo à télécharger). Ses textes sont en français et en anglais, dans des
   fenêtres Windows classiques.
4. Lancez le jeu. Le premier démarrage prend quelques minutes, sans rien dire, pendant que BepInEx prépare
   ses fichiers : attendez d'entendre « Kingdom Access ».
5. Réglez votre lecteur d'écran : voir l'étape 3 de l'installation à la main, plus bas.

**Les mises à jour** sont automatiques : à chaque démarrage, le mod demande à GitHub s'il existe une version
plus récente, l'annonce, et elle s'installe quand vous fermez le jeu. Pour l'éviter, désactivez « Mettre à
jour le mod automatiquement » dans le menu F8, section « Général ». Vos réglages, vos raccourcis et les sons
que vous avez remplacés sont gardés.

**Pour réparer, mettre à jour ou désinstaller**, ouvrez « Kingdom Access Setup » dans le menu Démarrer, ou
relancez l'installateur.

### Installation à la main

Un mod installé de cette façon ne se met pas à jour tout seul.

1. **BepInEx 6 (IL2CPP), corrigé pour ce jeu.** Depuis la mise à jour du jeu de décembre 2026, utilisez
   la version préparée par abevol : [BepInEx be.793 KTC Fix](https://github.com/abevol/KTC-ModDevLibs/releases/tag/bepinex-be.793-ktc.1)
   ([téléchargement direct](https://github.com/abevol/KTC-ModDevLibs/releases/download/bepinex-be.793-ktc.1/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0-KTC-Fix.zip), environ 41 Mo). Les versions plus anciennes et la version officielle ne
   fonctionnent pas avec le jeu actuel. Ne prenez pas la be.794 du même auteur : elle plante au démarrage.
   - **Si vous aviez déjà BepInEx** : sortez d'abord les dossiers `core` et `interop` du dossier
     `BepInEx`. Gardez `plugins` et `config`.
   - Décompressez l'archive dans le dossier du jeu, en remplaçant les fichiers existants, de sorte que
     le dossier `BepInEx` et `winhttp.dll` soient à côté de `KingdomTwoCrowns.exe`. Les correctifs
     séparés demandés auparavant ne servent plus.

   Lancez le jeu une fois pour que BepInEx crée ses fichiers (le premier lancement est plus long).
2. **Le mod.** Décompressez l'archive `KingdomAccess-<version>.zip` dans le dossier du jeu (celui qui
   contient `KingdomTwoCrowns.exe`). Vous devez obtenir `BepInEx\plugins\KingdomAccess\` avec `KingdomAccess.BepInEx.dll`,
   `KingdomAccess.Core.dll`, `NAudio.Core.dll`, `NAudio.WinMM.dll`, `Tolk.dll`, `nvdaControllerClient64.dll`
   et les dossiers `Lang` et `Sounds`.
3. **Réglages du lecteur d'écran (conseillé).** NVDA coupe normalement la parole à chaque touche
   pressée, ce qui peut interrompre les annonces du mod dans un jeu. Dans les paramètres de NVDA,
   catégorie Clavier, décochez « Interrompre la parole pour les caractères tapés » et « Interrompre
   la parole pour la touche Entrée ». Faites-le dans un profil de configuration propre au jeu, pour
   que ça ne s'applique que là : le jeu ayant le focus, appuyez sur NVDA+Ctrl+P, choisissez
   « Nouveau », sélectionnez le déclencheur « Application actuelle », puis changez les deux réglages
   pendant que ce profil est actif. N'utilisez pas le mode veille de NVDA dans le jeu : il fait aussi
   taire le mod.

   **Utilisateurs de JAWS** : si les flèches semblent sans effet dans le jeu, le curseur virtuel de
   JAWS les capture peut-être ; désactivez-le pendant que vous jouez.
4. **Lancez le jeu** avec votre lecteur d'écran. Après quelques secondes, vous devez entendre
   « Kingdom Access version ... chargée ».

## Configuration

Appuyez sur **F8** en jeu (ou maintenez LB et RB, puis Menu), ou choisissez **Kingdom Access** dans
l'écran Options du jeu (juste avant le bouton des commandes), pour le menu de configuration : haut et
bas pour parcourir, gauche et droite pour changer une valeur, Page haut et Page bas pour les
sections, Entrée pour enregistrer un nouveau raccourci, Échap pour fermer. Les changements sont
enregistrés et appliqués aussitôt. Si vous y désactivez le mod, **F8** ouvre toujours le menu pour le
réactiver. Tout reste aussi modifiable dans le fichier ci-dessous.

`BepInEx\config\kingdom.access.cfg` est créé au premier lancement. Chaque réglage et chaque
raccourci y est documenté (en anglais). Sections :

1. **General** : activation, langue forcée, voix Windows en secours, taille de l'historique.
2. **Announcements** : objet sélectionné par le jeu, objets croisés au galop, zones du royaume et
   des camps, textes à l'écran, capacités prêtes.
3. **Radar and scanner** : portées, limitation à la zone explorée et sa marge, portails détruits.
4. **Alerts and sounds** : alerte ennemis et sa distance, alerte couronne, moments de la journée, sons,
   sons des objets au survol (`HoverSounds`), portée du radar sonore (`SoundRadarRange`) et délai entre
   ses sons (`SoundRadarDelay`), carillon de paiement, balise de la grotte (`CaveBeacon`), balise du
   tutoriel (`TutorialBeacon`), sortie audio propre au mod (`IndependentAudio`) et son volume
   (`ModSoundVolume`).
5. **Menus** : lecture des menus, journal des menus (développement).
6. **Keys** : chaque raccourci, par exemple `Wallet = O`, `Radar = V`, `TargetDetails = X`.
   Les noms de touches sont ceux d'Unity (`F5`, `PageDown`, `LeftArrow`...) ; les modificateurs
   sont `Ctrl`, `Shift`, `Alt`. Une valeur vide désactive le raccourci. Les anciennes touches par
   défaut qui utilisaient Maj sont mises à jour automatiquement.
7. **Gamepad** : activation de la manette, blocage du jeu pendant qu'un bouton de couche est
   maintenu, boutons de couche, et chaque raccourci manette (par exemple `PadWallet = RB+A`).
8. **Internal** : utilisé par le mod, ne pas modifier.
9. **Tutorial** : niveau d'aide (`TutorialHelp` = full, short ou off, soit complète, courte ou
   désactivée), leçon, aide quand on est bloqué et son délai, repères de progression, moins
   d'annonces, rappel des touches utiles.

Relancez le jeu après avoir modifié le fichier. Les sons sont des fichiers WAV dans
`plugins\KingdomAccess\Sounds` : remplacez-en un par votre propre fichier du même nom.

## Langues

Le français et l'anglais ont été écrits à la main ; les autres langues ont été traduites avec l'aide
d'une IA et n'ont pas encore été relues par des locuteurs natifs : toute correction est la bienvenue.
Les textes du mod sont dans [`Localization/`](Localization/README.md), un fichier JSON par
langue. Pour ajouter une langue : copier `en.json`, traduire les valeurs, vérifier avec
`python tools/check_localization.py`. Voir le [guide de traduction](Localization/README.md).

## Encore à tester

Ces parties fonctionnent en principe mais n'ont pas été confirmées en jeu, ou seulement en partie :

- Manette : tester chaque raccourci des deux couches avec une vraie manette, et vérifier que le jeu
  reprend la manette quand LB ou RB est relâché. LB et RB sont supposés inutilisés par le jeu.
- Annonces au galop : peuvent demander un réglage (trop ou pas assez).
- Lecture des textes à l'écran : peut être trop bavarde par endroits (désactivable).
- Fonctions multijoueur.
- Sons des objets et radar sonore : les sons sont-ils assez distincts et clairs ? (à écouter avec Alt+N).

Quand quelque chose ne va pas, `Alt+F3` à côté écrit toute l'île dans
`BepInEx\LogOutput.log` : joignez ce fichier à votre signalement.

## Compiler

Voir la section [Building from source](README.md#building-from-source) de la version anglaise
(SDK .NET 6 ou plus, BepInEx 6 IL2CPP installé et lancé une fois, `lib/native`, puis
`dotnet build KingdomAccess.slnx -c Release`).

## Remerciements

Ce mod s'inspire des fonctions d'accessibilité du mod KingdomEnhanced (raccourcis vocaux et
radar), sans en reprendre le code. Voir la section [Credits](README.md#credits) de la version anglaise. Ce projet n'est pas affilié
aux développeurs ni à l'éditeur du jeu et ne distribue aucun code ni élément du jeu.

## Licence

[MIT](LICENSE). Vous pouvez utiliser, modifier et redistribuer ce code, y compris dans vos
propres mods, à condition de conserver la mention de copyright, qui cite l'auteur :
Alexis (kaminosekai54). Les bibliothèques tierces (Tolk, client NVDA) gardent leurs propres licences.
