# MonProfIA - Plateforme d'apprentissage pour étudiants

Une plateforme web moderne pour accompagner les étudiants dans leur apprentissage avec une architecture clean et scalable.

## 🎯 Caractéristiques

- ✅ Authentification JWT sécurisée
- ✅ Architecture Clean Architecture (Backend)
- ✅ Frontend React moderne avec TypeScript
- ✅ Base de données PostgreSQL
- ✅ API REST avec ASP.NET Core
- ✅ Docker pour le développement
- ✅ CI/CD prêt (GitHub Actions)

## 🚀 Démarrage rapide

### Prérequis

- **.NET 8.0** - [Télécharger](https://dotnet.microsoft.com/en-us/download)
- **Node.js 20+** - [Télécharger](https://nodejs.org/)
- **Docker & Docker Compose** (optionnel) - [Télécharger](https://www.docker.com/)
- **PostgreSQL 16** (si pas Docker)

### Installation locale

#### 1. Backend

```bash
# Accéder au répertoire du projet
cd C:\Users\GANEMA\RiderProjects\monprofai

# Restaurer les dépendances
dotnet restore src/Backend/MonProfAI.Api/MonProfAI.Api.csproj

# Créer la base de données
# Assurez-vous que PostgreSQL est en cours d'exécution
# Puis exécutez les migrations
dotnet ef database update -p src/Backend/MonProfAI.Infrastructure -s src/Backend/MonProfAI.Api

# Lancer l'API
cd src/Backend/MonProfAI.Api
dotnet run
```

En local, `dotnet run` utilise l'environnement `Development` et se connecte à PostgreSQL sur `localhost:5432` (voir `appsettings.Development.json`).

L'API sera disponible sur `http://localhost:5000`

#### 2. Frontend

```bash
# Accéder au répertoire du frontend
cd src/Frontend

# Installer les dépendances
npm install

# Lancer le serveur de développement
npm run dev
```

L'application sera disponible sur `http://localhost:3000`

### Utilisation avec Docker

```bash
# Démarrer tous les services
docker-compose -f infra/docker/docker-compose.yml up -d

# Les services seront disponibles sur:
# - API: http://localhost:5000
# - Frontend: http://localhost:3000
# - PostgreSQL: localhost:5432

# Arrêter les services
docker-compose -f infra/docker/docker-compose.yml down
```

## 📁 Structure du projet

```
monprofai/
├── src/
│   ├── Backend/                      # API ASP.NET Core
│   │   ├── MonProfAI.Api/           # Point d'entrée de l'API
│   │   ├── MonProfAI.Application/   # Logique métier (CQRS/MediatR)
│   │   ├── MonProfAI.Domain/        # Modèles de domaine
│   │   └── MonProfAI.Infrastructure/ # Accès données, services
│   │
│   └── Frontend/                     # Application React
│       ├── src/
│       │   ├── api/                 # Clients API
│       │   ├── components/          # Composants réutilisables
│       │   ├── pages/               # Pages
│       │   ├── store/               # State management (Zustand)
│       │   └── types/               # Types TypeScript
│       └── index.html
│
├── infra/
│   ├── docker/                       # Configuration Docker
│   └── database/
│       └── migrations/              # Scripts SQL
│
├── .github/
│   └── workflows/                    # CI/CD
│
└── docs/                             # Documentation
```

## 🏗️ Architecture

### Backend - Clean Architecture

```
Domain Layer
    ↓
Application Layer (CQRS/MediatR)
    ↓
Infrastructure Layer (EF Core, JWT, Repositories)
    ↓
API Layer (REST Controllers)
```

**Avantages:**
- Séparation des responsabilités
- Facile à tester
- Scalable et maintenable

### Frontend - React + TypeScript

**Stack:**
- Vite (bundler rapide)
- React Router (navigation)
- Zustand (state management)
- TailwindCSS (styling)
- Axios (HTTP client)

## 🔐 Authentification

### Flux d'authentification

1. **Inscription** - Créer un compte avec email/mot de passe
2. **Login** - Obtenir access token + refresh token
3. **Requêtes authentifiées** - Envoyer token dans header Authorization
4. **Refresh** - Utiliser refresh token pour obtenir nouveau access token

### Tokens JWT

- **Access Token** - Valide 1 heure
- **Refresh Token** - Valide 7 jours

## 🤖 Professeur IA

Le backend appelle un modèle d'IA pour répondre aux élèves. Deux fournisseurs sont branchés derrière la même interface (`IAiChatService`), au choix avec `AI_PROVIDER` :

| `AI_PROVIDER` | Cerveau du prof | Clé |
|---|---|---|
| `openai` | GPT (`Ai:OpenAi:Model`, par défaut `gpt-5.5`), via l'API Responses | `OPENAI_API_KEY` |
| `anthropic` (par défaut) | Claude (`Ai:Model`) | `AI_API_KEY` |

La voix ne dépend pas du cerveau choisi :

| Service | Rôle | Clé | Sans la clé |
|---|---|---|---|
| ElevenLabs | voix du prof : « Paul K », voix française pédagogique, modèle `eleven_v4_turbo` (`Ai:ElevenLabs`) | `ELEVENLABS_API_KEY` | voix OpenAI si `OPENAI_API_KEY`, sinon voix du navigateur |
| OpenAI | transcription de ce que dit l'élève (`gpt-4o-transcribe`) | `OPENAI_API_KEY` | reconnaissance vocale du navigateur |

Pour changer de voix, mets l'identifiant d'une autre voix de la bibliothèque ElevenLabs dans `Ai:ElevenLabs:VoiceId` (par exemple « Anaïs - Instructor », `5OnMHwgTFgvPVwE8jP6B`, pour une voix féminine).

### Configurer la clé

1. Copie `.env.example` en `.env` à la racine (le fichier `.env` est ignoré par git).
2. Renseigne `AI_PROVIDER=` et la clé du fournisseur choisi : `OPENAI_API_KEY=` (platform.openai.com, avec des crédits sur le compte : l'abonnement ChatGPT ne suffit pas) ou `AI_API_KEY=` (console.anthropic.com).
3. Relance l'API. Docker Compose transmet les variables au conteneur, et `dotnet run` les lit directement dans `.env`.

Les clés restent sur le serveur : elles ne sont jamais renvoyées au navigateur. Ne les préfixe surtout pas par `VITE_`, sinon Vite les intégrerait au code du frontend. Sans clé, l'API démarre quand même et la route répond `503` avec un message clair.

Les modèles, la voix et son ton se règlent dans `appsettings.json`, section `Ai:OpenAi` (`Model`, `ReasoningEffort`, `SpeechModel`, `Voice`, `VoiceInstructions`, `TranscriptionModel`).

### Le cours interactif

C'est la façon principale d'apprendre : une séance guidée par le prof, au tableau et à l'oral.

- **Deux entrées** : **Commencer un cours** sur le tableau de bord (`/cours`), où le prof lit la progression de l'élève et choisit la notion ; ou une notion choisie dans la liste, dans « Ma progression » ou ailleurs (`/cours/n/:notionId`), où le cours démarre directement dessus. Un cours se reprend depuis la liste des conversations (`/cours/c/:id`).
- **Le tableau partagé** : pendant qu'il explique, le prof écrit les formules et dessine (repères, plan complexe, cercle trigonométrique, points, segments, vecteurs, droites, cercles, angles, courbes de fonctions). Ce sont des **outils** que le modèle appelle ([`BoardTools`](src/Backend/MonProfAI.Application/UseCases/Board/BoardTools.cs)) : le serveur vérifie chaque appel avant de l'envoyer à la page (`event: board`), l'enregistre avec le message, et le tableau est redessiné à l'identique quand on reprend la conversation. Le tableau existe aussi dans le chat libre.
- **Le plan de séance et la conduite des étapes** sont décrits dans [`CoursePrompt.md`](src/Backend/MonProfAI.Application/UseCases/Course/CoursePrompt.md) (fichier à part, modifiable ; voir « Le plan de séance adaptatif » plus bas). Le prof a pour cela des outils exécutés par le serveur : `lire_progression` (maîtrise et suggestions de [`CourseRecommender`](src/Backend/MonProfAI.Application/UseCases/Course/CourseRecommender.cs), règle isolée et testée), `choisir_notion`, `proposer_exercice` (exercice enregistré et rattaché au cours), `donner_indice` (mêmes règles que l'écran de résolution, appliquées par le serveur) et `enregistrer_reponse`. **Le modèle ne fixe jamais la maîtrise** : il enregistre les réponses, et le serveur applique `MasteryRule`.
- **Les exercices** : le prof choisit l'exercice selon la maîtrise de la notion (environ 70 à 80 % de chances de réussite), le présente en une phrase et propose le chrono (**sans chrono**, **chrono indicatif** ou **mode défi**, aussi en boutons rapides). L'élève répond étape par étape ; le prof classe chaque réponse avec `enregistrer_reponse` (`analyse` : `juste`, `erreur_calcul` ou `erreur_methode`, et pour une erreur de méthode `notion_en_difficulte`). Une erreur de calcul est désignée sans être corrigée (« Revérifie ta ligne 2 ») ; une erreur de méthode est enregistrée sur la notion qui pose problème, que `lire_progression` rappelle ensuite. Une étape intermédiaire juste (`finale: false`) n'est pas enregistrée : seule la réponse finale juste termine l'exercice.
- **Indices à la demande** : le prof n'en donne pas de lui-même. L'élève en demande un (bouton « Demander un indice »), ou, après environ 3 minutes sans activité sur un exercice ouvert (ni message, ni frappe, ni trait sur la feuille, ni micro), la page prévient le prof, qui **propose** un indice (deux fois au plus par exercice, jamais pendant un examen).
- **Le chrono et l'examen** : l'outil `chrono` (vérifié par le serveur : 240 min et 10 parties au plus, 1 min au moins par partie) affiche un compte à rebours ([`CourseTimer`](src/Frontend/src/components/CourseTimer.tsx)) que l'élève peut **mettre en pause** ou **désactiver** ; il survit au rechargement de la page. Sur « fais-moi un examen complet avec temps répartis », le prof donne plusieurs exercices (éventuellement sur d'autres notions, `notion_id` de `proposer_exercice`) avec un barème et lance un chrono en mode examen, une partie par exercice ; pas de correction ni d'indice avant la fin, puis correction, note sur 20 et notions à retravailler. Quand le temps d'un défi ou d'un examen est écoulé (ou si l'élève désactive le chrono), la page envoie au prof un message caché (`[Chrono] …`) ; ces messages de la page ne s'affichent pas dans la conversation.
- **À l'oral** : le prof parle (phrase par phrase, formules dites en mots : « a sur b », « x au carré ») et chaque dessin apparaît quand la voix l'atteint. L'élève appuie sur le micro pour parler ; ses mots s'affichent pendant qu'il parle et partent quand il fait une pause ; parler interrompt le prof. Les sous-titres restent dans la conversation, aucun audio n'est enregistré. La voix passe par deux interfaces ([`speechServices.ts`](src/Frontend/src/voice/speechServices.ts)). Quand le serveur a les clés, elle vient du serveur : chaque phrase est générée par ElevenLabs (ou OpenAI) (`POST /api/voice/speech`, MP3, les phrases suivantes sont préparées pendant que le prof parle), et la réponse de l'élève est enregistrée jusqu'à ce qu'il se taise puis transcrite par OpenAI (`POST /api/voice/transcription`). Sinon, ou si le service échoue, ce sont la synthèse et la reconnaissance vocales du navigateur (au mieux dans Chrome et Edge). `GET /api/voice/status` dit ce que le serveur sait faire (`speech`, `transcription`).
- **Le prof voit ce que fait l'élève** : l'élève écrit sur **sa feuille** (doigt, stylet, souris) ; quand il fait une pause (« Le prof regarde », activé par défaut) ou appuie sur « Montrer au prof », une capture part avec sa question. Il peut aussi **montrer sa copie** à la caméra ou envoyer une photo. Le prof lit l'image, désigne la ligne et l'erreur et l'**entoure** sur la feuille, sans corriger à la place de l'élève. Les images servent à une réponse et ne sont jamais enregistrées.
- **Route** : `POST /api/tutor/ask` avec `"mode": "course"` pour commencer un cours (et `"images": [{ "data": "data:image/png;base64,..." }]`, deux au plus, pour une capture ou une photo). Le flux contient aussi `event: board` et `event: course` (notion choisie, exercice, indice, réponse avec le type d'erreur, résultat, chrono). `GET /api/conversations/{id}/course` renvoie les exercices du cours avec indices, réponses et résultats.

### Mémoire, carte des notions, flashcards et plan d'étude

- **Le prof garde la mémoire** : en fin de cours, le prof enregistre un bilan avec l'outil `enregistrer_bilan` (`resume`, `a_revoir`), stocké sur la conversation (`Summary`). Au cours suivant, le serveur lui donne les 3 derniers cours (bilans, exercices, erreurs de méthode) et la prochaine séance du plan ([`CourseMemory`](src/Backend/MonProfAI.Application/UseCases/Course/CourseMemory.cs)) : il commence par rappeler où l'élève en était (« La dernière fois tu bloquais sur l'argument, on reprend 5 minutes avant d'avancer ? ») ou propose un résumé de la séance passée. Le tableau de bord affiche « La dernière fois » (`lastCourse` de `GET /api/progress`).
- **Carte des notions** (`/carte`) : chaque notion est un rond coloré selon sa **note de maîtrise (0 à 100 %)**, du rouge (fragile, < 40 %) au vert (maîtrisée, ≥ 75 %). Un clic ouvre la notion : sa note, ses prérequis (entourés sur la carte, `prerequisiteIds` de `GET /api/notions`), « Revenir sur ce point » (un cours sur la notion) et ses flashcards.
- **Flashcards** (`/flashcards/:notionId`) : le prof prépare 8 à 12 cartes (définition, formule, méthode, exemple, piège) adaptées à la classe de l'élève et à ses erreurs. Révision à l'écran (la carte se retourne, « Je savais » / « À revoir ») avec des boîtes de Leitner (la carte revient après 0, 1, 3, 7 puis 14 jours). **Téléchargement en PDF** (A4, 8 cartes par page, page des questions puis page des réponses en miroir pour l'impression recto verso, traits de coupe) et **export Anki** (fichier texte à importer, formules en MathJax). Routes : `GET /api/flashcards?notionId=`, `POST /api/flashcards/generate` (`{ notionId, regenerate }`), `POST /api/flashcards/{id}/review` (`{ known }`).
- **Diagnostic puis plan d'étude** (`/plan`) : avant de générer le plan, un mini-diagnostic de 6 questions (QCM sur des notions de la classe, réparties entre les chapitres, avec « Je ne sais pas »). Les réponses mettent à jour la maîtrise ([`DiagnosticRule`](src/Backend/MonProfAI.Application/UseCases/StudyPlans/StudyPlanRules.cs)) ; l'élève choisit son rythme (séances par semaine, durée) et le serveur construit le plan ([`StudyPlanBuilder`](src/Backend/MonProfAI.Application/UseCases/StudyPlans/StudyPlanRules.cs)) : notions fragiles d'abord (deux séances), un prérequis non maîtrisé avant la notion qui en dépend, sur 6 semaines au plus. Routes : `POST /api/study-plan/diagnostic`, `POST /api/study-plan/diagnostic/{id}` (`{ answers: [{ questionId, choice }], sessionsPerWeek, sessionMinutes, goal }`, `choice: -1` pour « je ne sais pas »), `GET /api/study-plan` (`204` sans plan).
- **Paul corrige sur la feuille** : sur « Montrer à Paul », la capture part avec un léger quadrillage gradué (0,1 … 0,9, invisible pour l'élève) ; le prof entoure l'erreur en rouge (`entourer`) et écrit un mot à côté (« oublie pas le −1 »). La boucle se dessine au stylo rouge, le mot apparaît ensuite ; « Effacer tout » efface aussi ces marques.
- **Qui parle** : trois états distincts sous le nom du prof : **Paul parle** (onde qui suit sa voix), **Paul t'écoute** (micro qui pulse, onde qui suit la voix de l'élève) et **Paul réfléchit** (petits points animés).
- **Le chrono seulement pendant les exercices** : le temps passé sur l'exercice s'affiche dans l'en-tête tant qu'un exercice est ouvert ; le chrono du prof (défi, examen) n'est visible que pendant un exercice ou un examen.
- **Écran de fin de séance** : « Terminer » ouvre le bilan : notions travaillées avec la maîtrise avant et après (40 % → 75 %), le mot de Paul, ce qu'il reste à revoir (son bilan et les erreurs de méthode) et la date de la prochaine révision ([`CourseRecap`](src/Backend/MonProfAI.Application/UseCases/Course/CourseRecap.cs) : la première flashcard due, ou 1, 3 ou 7 jours selon la maîtrise). Données : `recap` de `GET /api/conversations/{id}/course`.
- **« Je n'ai pas compris »** : chaque bloc d'une réponse du prof (cours et chat) a ce bouton ; il renvoie le passage au prof, qui le réexplique autrement, plus simplement, avec un exemple.

### Le plan de séance adaptatif

Il n'y a plus de déroulé fixe en 4 étapes : chaque séance a **son plan**, construit à partir de ce que l'élève veut faire et de son profil, et affiché en haut du cours. Le code est dans [`UseCases/CoursePlans`](src/Backend/MonProfAI.Application/UseCases/CoursePlans) et [`components/coursePlan`](src/Frontend/src/components/coursePlan).

- **Détection de l'intention** ([`IntentDetector`](src/Backend/MonProfAI.Application/UseCases/CoursePlans/IntentDetector.cs), règles testées, sans appel au modèle) : `aucune` (« salut », « je sais pas »), `notion` (« je veux travailler les complexes »), `exercice` (un énoncé ou une photo), `entrainement` (« donne-moi des exos »), `revision` (« j'ai un DS jeudi sur les dérivées », avec l'échéance), `question` (« c'est quoi un conjugué ? »). Le résultat est une indication donnée au prof : s'il n'est pas sûr, Paul pose **une** question courte ; pour `aucune` et `question`, pas de plan.
- **Générateur** ([`PlanGenerator`](src/Backend/MonProfAI.Application/UseCases/CoursePlans/PlanGenerator.cs), pur et testé) : le nombre et le nom des étapes dépendent de l'intention et du profil (maîtrise de la notion, prérequis fragiles < 40 %, erreurs de méthode répétées, notions du chapitre pour une révision). Deux élèves qui demandent la même notion n'ont pas le même plan : maîtrise faible → diagnostic, rappels, cours, exemple, exercices guidés, flashcards ; notion maîtrisée → exercices d'approfondissement et flashcards. Chaque étape a une **raison** courte montrée à l'élève (« Prérequis fragile : maîtrise à 30 % »).
- **Les outils du prof** ([`CoursePlanTools`](src/Backend/MonProfAI.Application/UseCases/CoursePlans/CoursePlanTools.cs)) : `creer_plan`, `ajouter_etape(position, etape)`, `sauter_etape(id, raison)`, `remplacer_plan` (l'ancien est gardé et proposé à une prochaine séance, qui peut le reprendre avec `reprendre_plan_id`) et `terminer_etape(id, resultat)`. Les règles ([`CoursePlanRules`](src/Backend/MonProfAI.Application/UseCases/CoursePlans/CoursePlanRules.cs)) sont appliquées par le serveur : une étape en cours à la fois, la suivante démarre quand elle se termine. Pour un diagnostic, un rappel, un cours ou une reprise, `resultat` (`acquis`, `fragile`, `non_acquis`) met à jour la maîtrise par `DiagnosticRule` ; les exercices comptent déjà par leur résultat.
- **L'élève garde la main** : survoler ou toucher une étape affiche sa raison ; il peut **sauter** une étape, **revenir** à une étape précédente, ou demander d'en **ajouter** une (le bouton « + » envoie la demande à Paul). Un message caché `[Page] …` prévient Paul, qui s'adapte.
- **À l'écran** : sans plan, « Pas encore de plan — dis à Paul ce que tu veux faire » et 3 suggestions tirées de la progression (prochaine séance du plan d'étude, flashcards à revoir, notions fragiles). Quand le plan apparaît : animation discrète, type de séance (« Apprendre une notion », « Résoudre un exercice », « Réviser un contrôle »…), étapes faites cochées en vert, étape en cours en couleur, étapes à venir grisées, étape sautée barrée ; une étape ajoutée ou sautée s'illumine un instant. Sur téléphone, la bande défile horizontalement. Les formules des étapes sont rendues avec KaTeX.
- **Reprise** : le plan est enregistré (tables `CoursePlans`, `CoursePlanSteps`) ; une séance interrompue reprend à l'étape où elle s'était arrêtée.
- **Routes** : `plan` dans `GET /api/conversations/{id}/course` ; `POST /api/conversations/{id}/plan/steps/{etape}/skip` et `…/goto` (`404` si le cours n'est pas à l'élève, `409` si la règle refuse) ; `GET /api/course/suggestions`. Le flux du prof contient `event: course` avec `{"type":"plan","changement":"cree|remplace|ajoutee|sautee|faite","etape":"e3","plan":{…}}`.

### La page d'accueil

`/dashboard`, en une seule requête `GET /api/home?tzOffset=<Date.getTimezoneOffset()>` ([`GetHomeQuery`](src/Backend/MonProfAI.Application/UseCases/Home/GetHomeQuery.cs), calculs purs et testés dans [`HomeRules`](src/Backend/MonProfAI.Application/UseCases/Home/HomeRules.cs)) :

- **Menu** à gauche (en onglets sur téléphone), commun à toutes les pages ([`AppShell`](src/Frontend/src/components/AppShell.tsx)) : Accueil, Programme, Réviser (nombre de flashcards à revoir), Mes séances, Mon planning ; Paramètres, nom et classe en bas.
- **Prochain contrôle** en haut à droite (« Prochain contrôle *jeudi 10 décembre* · dérivation ») : le plus proche entre celui que Paul a noté (quand l'élève dit « j'ai un DS jeudi », il passe la date à `creer_plan`, `echeance` AAAA-MM-JJ) et ceux que l'élève a ajoutés dans **Mon planning**.
- **Nouveau cours avec Paul** : ce qu'il veut travailler ou l'énoncé d'un exercice, une photo ou le micro, et le **cours du prof** (voir plus bas) ; « Démarrer » ouvre le cours avec ce message, et Paul construit le plan tout de suite.
- **Reprendre** : le dernier cours, son chapitre, l'étape du plan (« Exemple guidé, étape 2 sur 4 »), la dernière question de Paul et les dernières formules du tableau (KaTeX).
- **À faire aujourd'hui** : exercices faits aujourd'hui (cochés), flashcards à revoir, une notion sur laquelle il a fait des erreurs de méthode dans la semaine, la prochaine séance du plan d'étude.
- **Ta semaine** : minutes de travail par jour, de lundi à dimanche, dans le fuseau de l'élève (écarts entre messages de moins de 10 minutes, plus une minute par fin de séance).
- **Programme** de sa classe, **matière par matière** (celles qu'il a choisies dans le questionnaire) : maîtrise moyenne de chaque chapitre (« pas commencé » tant qu'aucune notion n'est travaillée), le chapitre du cours en cours signalé. Une matière choisie sans programme détaillé pour sa classe (ou « Autre ») est signalée : Paul l'aide alors à partir du cours de son professeur.
- **Plan d'étude** : la prochaine séance, ou le lien vers le diagnostic.

### Les pages du menu

Une question par page. Routes dans [`StudentPagesController`](src/Backend/MonProfAI.Api/Controllers/StudentPagesController.cs), toutes authentifiées et limitées aux données de l'élève.

- **Programme** (`/programme`, « Où j'en suis dans le chapitre ? ») : ses matières, chapitre par chapitre, avec la maîtrise de chaque chapitre et de chaque notion, le nombre d'exercices et de flashcards. `GET /api/programme`. Un chapitre s'ouvre sur `/programme/:chapterId` (`GET /api/programme/chapters/{id}`) : la **fiche de cours**, ses exercices et ses flashcards, les cours du prof joints à ce chapitre, et « Travailler ce chapitre avec Paul ». Remplace les anciennes pages Exercices, Flashcards et Progression (`/progress` redirige ici).
- **La fiche de cours** est écrite par Paul à la demande (`POST /api/programme/chapters/{id}/sheet`, `?rewrite=true` pour la réécrire) : Markdown + LaTeX, une partie par notion, définitions, méthode, exemple corrigé, pièges. Elle est gardée dans `ChapterSheets` et la même pour tous les élèves ; elle s'imprime sans le menu.
- **Réviser** (`/reviser`, « Je veux m'entraîner ») : les flashcards du jour par notion, des **séries d'exercices** sur les notions les plus fragiles, et le **mode contrôle** (un chapitre, 20 à 60 minutes) qui ouvre un cours où Paul donne un sujet chronométré, corrigé à la fin.
- **Mes séances** (`/seances`, « On avait vu quoi la dernière fois ? ») : `GET /api/sessions`, ses cours avec Paul, du plus récent au plus ancien : date, durée, chapitre, résumé (ou la dernière question de Paul), formules du tableau, étape du plan, exercices faits et réussis, cours du prof joints. « Continuer » ou « Rouvrir » reprend la séance.
- **Mon planning** (`/planning`, « Comment je m'organise ? ») : **un seul emploi du temps** où tout se trouve.
  - **Le calendrier de la semaine**, modifiable. Un clic sur un créneau ou « + Ajouter » ajoute un élément, un clic sur un élément le modifie ou le supprime. Trois genres :
    - *cours en classe* : l'EDT scolaire, matière, salle ;
    - *séance avec Paul* : « Commencer maintenant » ouvre le cours ;
    - *autre activité*.
  - Les activités reviennent **chaque semaine** ou ont lieu **une seule fois**. On passe à la semaine précédente ou suivante. Sur téléphone, un jour à la fois.
  - **Un contrôle est un cours en classe**, une seule fois, dont le nom le dit : « Contrôle de maths », « DS », « interro », « évaluation », « bac blanc »… Il s'affiche en rouge, « Réviser avec Paul » ouvre un cours pour le préparer, et il compte comme contrôle pour l'accueil (« Prochain contrôle ») et pour Paul (`ScheduleRules.IsTest`). Les contrôles notés avant (`/api/planning/tests`) restent affichés en haut de leur jour.
  - **Exporter** : un fichier `.ics` (iCalendar) pour Google Agenda, Apple Calendrier, Outlook… Les cours de chaque semaine se répètent (`RRULE`) et les rappels sont gardés (`VALARM`). **Imprimer** imprime la semaine affichée, sans le menu. Code : [`ical.ts`](src/Frontend/src/components/planning/ical.ts).
  - **Importer** : un fichier `.ics` exporté de Pronote, de l'ENT, de Google Agenda ou d'Outlook, lu dans le navigateur.
    - Les cours répétés (`RRULE` hebdomadaire) deviennent des cours de chaque semaine.
    - Comme Pronote et les ENT exportent chaque cours un par un, un cours trouvé le même jour, aux mêmes heures et dans au moins deux semaines différentes devient aussi un cours de chaque semaine. Dans un fichier d'une seule semaine, tous les cours le deviennent.
    - Les autres sont gardés une fois, de aujourd'hui à dans un an. Les journées entières sont laissées de côté.
    - La matière est devinée d'après le nom (« MATHEMATIQUES » → Mathématiques).
    - Un aperçu montre ce qui sera importé, avec « Remplacer mes cours en classe actuels ».
    - `POST /api/planning/events/import` `{ events, replaceSchool }` vérifie chaque cours comme un ajout à la main, saute ceux déjà présents et renvoie `{ imported, duplicates, refused, reasons }`.
  - Routes : `GET/POST /api/planning/events`, `PUT/DELETE /api/planning/events/{id}` (heures « HH:mm », 150 activités au plus), table `ScheduleEvents`.
  - **Le plan d'étude** est dans le calendrier : au-dessus de chaque semaine, les séances que le plan prévoit pour cette semaine (et, cette semaine, celles en retard). Un clic sur une séance « à placer » la met dans un créneau comme séance avec Paul (durée du plan, rappel activé). Elle affiche ensuite son jour et son heure, et « Commencer maintenant » ouvre le cours sur sa notion. Le mini-diagnostic, pour faire ou refaire le plan, est sur `/plan`.
  - **Rappels** :
    - la **cloche** en haut de chaque activité active ou coupe son rappel (à l'heure, 5 min… 2 h avant, ou la veille) ;
    - quand MonProfIA est ouvert, sur n'importe quelle page, le rappel s'affiche en bas de l'écran (« Commencer avec Paul » pour une séance), et en notification du navigateur si l'élève l'a autorisée ;
    - un rappel ne sonne qu'une fois ([`Reminders`](src/Frontend/src/components/planning/Reminders.tsx)) ;
    - sans service worker ni serveur de notifications, rien ne sonne quand l'application est fermée.
  - **Paul** reçoit dans son prompt l'emploi du temps et les contrôles des trois semaines à venir. L'emploi du temps comprend ses cours en classe, jour par jour, et les séances prévues avec lui dans la semaine. Il en tient compte pour ses plans et pour proposer quand travailler ([`ScheduleRules`](src/Backend/MonProfAI.Application/UseCases/Planning/ScheduleCommands.cs), [`SchoolTestRules`](src/Backend/MonProfAI.Application/UseCases/Planning/SchoolTestCommands.cs)).
- **Paramètres** (`/parametres`) : la classe, les matières, l'objectif et la façon d'expliquer (les réponses du questionnaire, modifiables), le compte et la déconnexion.

### La classe et les matières du questionnaire

Le questionnaire d'accueil demande la **classe** et les **matières à travailler avec Paul** (aucune = toutes). [`StudentScope`](src/Backend/MonProfAI.Application/UseCases/Programme/StudentScope.cs) en tire ce que l'élève étudie, et tout ce qui montre ou propose un morceau du programme passe par lui :

- l'accueil (programme de sa classe, par matière), `GET /api/notions` (ses matières, de la 6ème jusqu'à sa classe : carte des notions, choix d'une notion), les suggestions d'un cours sans plan, le diagnostic et le plan d'étude ;
- Paul : son prompt donne la classe et les matières (« au niveau et selon le programme de 6ème »), `lire_progression` et `chercher_notion` ne cherchent que dans ses matières.

En 6ème, SVT, physique-chimie et technologie forment une seule matière, *Sciences et technologie* (cycle 3) : [`SchoolSubjects.CodeFor`](src/Backend/MonProfAI.Domain/Entities/SchoolSubjects.cs). Les matières choisies sont gardées dans la colonne `StrugglingSubjects` du profil (son premier nom).

### Le cours du professeur

L'élève peut joindre le **support de cours de son professeur** : bouton « Cours du prof » sur l'accueil (avant « Démarrer »), ou le trombone dans un cours. Paul le suit pour toute la séance : mêmes définitions, mêmes notations, mêmes méthodes, exercices du même genre, et il dit quand il s'appuie dessus (« dans ton cours, la définition 2 dit… »).

- `POST /api/course/documents` (multipart, champ `file`, 10 Mo au plus) : **PDF** (couche texte lue avec PdfPig, 60 pages au plus), **Word .docx**, **texte**, ou **photo** JPEG/PNG/WebP (recopiée par le modèle, formules en LaTeX). Renvoie l'identifiant, le nombre de pages et un extrait. Un PDF scanné sans texte est refusé avec un message (« prends les pages en photo »).
- Le document est joint au cours par le message suivant (`documentIds` de `POST /api/tutor/ask`), 3 par cours au plus. `GET /api/conversations/{id}/course` les liste ; `DELETE /api/course/documents/{id}` en retire un.
- **Seul le texte est gardé** (60 000 caractères au plus), jamais le fichier. Il est supprimé avec le cours ou le compte.
- À chaque réponse, le texte des supports (16 000 caractères au plus, partagés entre eux) est mis dans le prompt du cours, entre balises `<support>` : Paul a pour consigne de n'obéir à aucune instruction qui s'y trouverait.

Code : [`CourseDocumentCommands`](src/Backend/MonProfAI.Application/UseCases/CourseDocuments/CourseDocumentCommands.cs), [`CourseDocumentRules`](src/Backend/MonProfAI.Application/UseCases/CourseDocuments/CourseDocumentRules.cs), [`DocumentTextExtractor`](src/Backend/MonProfAI.Infrastructure/Documents/DocumentTextExtractor.cs).

### Interface

Depuis le tableau de bord, **Travailler avec mon prof IA** ouvre `/tutor`. L'élève y retrouve ses conversations passées (« Reprendre une conversation ») ou choisit une notion, chapitre par chapitre (sa classe est présélectionnée). Une nouvelle séance commence sur `/tutor/:notionId` ; dès la première question, l'adresse devient `/tutor/c/:conversationId`, qu'on peut recharger ou rouvrir plus tard. Les réponses s'affichent au fur et à mesure, en Markdown, et les formules mathématiques sont rendues avec KaTeX.

### Conversations

Chaque question et chaque réponse sont enregistrées dans les tables `Conversations` (élève, notion, dates) et `Messages` (conversation, rôle, contenu, date). À chaque question, les 20 derniers messages de la conversation sont renvoyés au modèle, qui garde ainsi le fil ; les plus anciens ne sont plus envoyés, pour limiter le coût de chaque appel. Une réponse interrompue (erreur, bouton « Arrêter ») est gardée telle que l'élève l'a vue.

Un élève n'accède qu'à ses propres conversations : celle d'un autre élève répond `404`, exactement comme une conversation qui n'existe pas.

### Routes

`GET /api/notions` (authentifiée) : matières → chapitres → notions, triés pour l'affichage ; seulement les matières de l'élève, de la 6ème à sa classe.

`GET /api/conversations` (authentifiée) : mes conversations, de la plus récente à la plus ancienne. `GET /api/conversations/{id}` : une de mes conversations avec ses messages.

`POST /api/tutor/ask` (authentifiée), corps : `{ "message": "...", "conversationId": "..." }` pour continuer une conversation, ou `{ "message": "...", "notionId": "..." }` pour en commencer une (la notion est facultative). L'historique n'est pas envoyé par le client : le serveur le relit en base.

La réponse arrive en streaming (Server-Sent Events) ; le premier événement donne la conversation où la question a été enregistrée :

```
event: conversation
data: {"conversationId":"..."}

data: {"text":"Une fraction "}

data: {"text":"représente un partage..."}

event: done
data: {}
```

| Situation | Réponse |
|-----------|---------|
| Pas connecté | `401` |
| Conversation inconnue ou d'un autre élève | `404`, `code: "ConversationNotFound"` |
| Question vide ou trop longue (> 2000 caractères) | `400` |
| Limite par élève atteinte | `429`, `code: "RateLimited"` |
| Clé absente ou invalide, quota du fournisseur dépassé, fournisseur indisponible | `503` |
| Fournisseur trop lent | `504`, `code: "Timeout"` |
| Réponse illisible ou vide | `502`, `code: "InvalidResponse"` |
| Le modèle refuse de répondre | `422`, `code: "Refused"` |
| Erreur après le début de la réponse | `event: error` dans le flux |

Chaque erreur contient un `message` en français à afficher tel quel à l'élève.

### Réglages (`appsettings.json`, section `Ai`)

| Clé | Défaut | Rôle |
|-----|--------|------|
| `Model` | `claude-opus-5-5` | Modèle utilisé |
| `MaxTokens` | `8000` | Longueur maximale d'une réponse (plafonne aussi son coût) |
| `TimeoutSeconds` | `60` | Délai maximal d'un appel |
| `RateLimit:PermitLimit` / `RateLimit:WindowMinutes` | `30` / `60` | Nombre de questions par élève et par fenêtre de temps |

### Exercices

Depuis le tableau de bord, **J'ai un exercice** ouvre `/exercises/new`. L'élève y colle ou tape son énoncé (texte, formules en LaTeX entre `$...$`), avec un aperçu des formules, et peut indiquer la notion concernée. S'il ne la connaît pas, le backend demande au modèle de la choisir parmi les notions du référentiel ; si le modèle n'en trouve aucune (ou n'est pas joignable), rien n'est enregistré et l'élève est invité à la choisir lui-même. L'élève arrive ensuite sur l'écran de résolution `/exercises/:id`, qui affiche l'énoncé et la notion et ouvre une séance avec le tuteur sur cet exercice.

- `POST /api/exercises` (authentifiée), corps `{ "statement": "...", "notionId": "..." }` (`notionId` facultatif) : `201` avec `{ id, notionId, notionDetected }`, `400` si l'énoncé est vide (ou dépasse 4000 caractères) ou la notion inconnue, `422` (`code: "NotionNotDetected"`) si aucune notion n'a été trouvée. Partage la limite de requêtes du tuteur, puisque la détection appelle le modèle.
- `GET /api/exercises/{id}` (authentifiée) : un de mes exercices, avec sa notion. `404` pour celui d'un autre élève.
- `POST /api/exercises/transcribe` (authentifiée, `multipart/form-data`, champ `image`) : lit l'énoncé sur une photo et renvoie `{ statement }`, avec les formules en LaTeX. Rien n'est enregistré, pas même la photo : le texte revient dans le champ de saisie, où l'élève le vérifie avant de valider. JPEG, PNG, WebP ou GIF de 5 Mo maximum, le format étant vérifié d'après le contenu du fichier. `422` (`code: "NotReadable"`) si la photo ne montre pas d'énoncé lisible. Partage la limite de requêtes du tuteur.

**Indices et réponses** : sur l'écran de résolution, l'élève peut proposer sa réponse à tout moment ; le modèle dit si elle est juste et, sinon, où est l'erreur, sans donner la solution. Il peut aussi débloquer des indices, un par un et dans l'ordre :

1. rappel de la notion utile ;
2. méthode à appliquer ;
3. première étape ;
4. solution complète expliquée, disponible seulement après les 3 premiers indices, après 3 réponses fausses, ou une fois l'exercice résolu.

Ces règles sont appliquées par le serveur, pas seulement par la page. Les indices déjà débloqués restent affichés, et chaque indice est généré une seule fois puis enregistré. Les prompts sont dans des fichiers à part, modifiables sans toucher au code : [`ExerciseHintPrompt.md`](src/Backend/MonProfAI.Application/UseCases/Exercises/Prompts/ExerciseHintPrompt.md) (consignes communes et une section `[[NIVEAU n]]` par indice) et [`AnswerCheckPrompt.md`](src/Backend/MonProfAI.Application/UseCases/Exercises/Prompts/AnswerCheckPrompt.md) (sa première ligne doit rester `JUSTE` ou `FAUX`).

- `POST /api/exercises/{id}/hints` `{ "level": 1-4 }` : `200` avec l'indice, `409` (`code: "HintLocked"`) si ce niveau n'est pas encore accessible.
- `POST /api/exercises/{id}/attempts` `{ "answer": "..." }` : `200` avec `{ isCorrect, feedback }`. Une réponse juste passe l'exercice en « résolu ».
- `GET /api/exercises/{id}` renvoie aussi les indices débloqués, les réponses proposées, le prochain niveau (`nextHintLevel`) et, si la solution est encore verrouillée, la raison (`solutionLockedReason`).

Pour vérifier les indices avec le vrai modèle après une modification des prompts (clé dans `.env`, seed chargé) :

```bash
dotnet run --project src/Backend/MonProfAI.Api -- hint-eval
```

Sur 3 exercices tests (fractions, Pythagore, équation), la commande vérifie que la solution est refusée d'emblée, qu'une réponse fausse est corrigée sans donner la solution, que les indices 1 à 3 ne donnent pas le résultat, que chaque indice est plus précis que le précédent et que la solution est juste. Elle écrit un rapport Markdown. Compter quelques centimes par passage.

**Résultats et maîtrise** : un exercice se termine une seule fois, au premier des deux événements suivants : une bonne réponse (réussite) ou la solution complète ouverte avant d'avoir réussi (échec). À ce moment, le résultat est enregistré dans `ExerciseResults` (indices utilisés, réponses proposées, réussite, date, maîtrise avant et après), et le score de la notion est mis à jour dans `NotionMasteries`. Les réponses ou indices suivants ne changent plus rien.

La règle de calcul est dans [`MasteryRule`](src/Backend/MonProfAI.Domain/Mastery/MasteryRule.cs), une fonction pure, isolée et testée (`MasteryRuleTests`). Le score (de 0 à 1, 0,3 pour une notion jamais travaillée) avance d'une fraction de la distance qui le sépare de sa cible : 1 en cas de réussite, 0 en cas d'échec.

| Fin de l'exercice | Effet (score de départ 0,5) |
|-------------------|-----------------------------|
| Réussite sans indice, du premier coup | forte hausse : moitié du chemin vers 1 (→ 0,75) |
| Réussite avec 1, 2, puis 3 indices ou plus | hausse de plus en plus faible (→ 0,675, 0,6, 0,55) |
| Réponses fausses avant la bonne | hausse réduite de 10 % par erreur, au plus de moitié |
| Échec (solution consultée) | baisse de 30 % du score (→ 0,35) |

Pour changer la règle, il suffit de modifier les constantes ou la fonction `MasteryRule.Next`, puis d'adapter `MasteryRuleTests`, qui fixent son comportement.

La page **Ma progression** (`/progress`, depuis le tableau de bord) montre la maîtrise de chaque notion, chapitre par chapitre (classe de l'élève présélectionnée), et les 10 derniers exercices terminés avec l'évolution de la maîtrise. Route : `GET /api/progress` (authentifiée), qui renvoie seulement les données de l'élève connecté.

**Exercice en photo** : sur la page de saisie, « Prendre une photo » ouvre l'appareil photo sur téléphone, et « Importer une image » ouvre la galerie ou les fichiers. Avant l'envoi, le navigateur réduit l'image à 2000 px de côté au maximum et la convertit en JPEG : une photo de téléphone de plusieurs Mo pèse alors quelques dizaines de Ko, ce qui accélère l'envoi et réduit le coût de l'appel au modèle.

### Le prompt du tuteur

Les consignes pédagogiques du tuteur sont dans [`TutorSystemPrompt.md`](src/Backend/MonProfAI.Application/UseCases/Tutor/TutorSystemPrompt.md), un fichier à part qu'on peut modifier sans toucher au code (il est intégré à la compilation : relance l'API après une modification). Il décrit :

- la séance : expliquer la notion au niveau de l'élève, puis poser une question courte de vérification ; changer d'approche après une erreur au lieu de répéter ;
- les devoirs : ne jamais faire l'exercice à la place de l'élève, l'aider à démarrer ;
- le ton : bienveillant, encourageant, adapté à l'âge ;
- les limites : refus poli des sujets hors scolaire ou inappropriés pour des mineurs, numéros d'aide (3018, 119, 3114) si l'élève exprime de la détresse.

`TutorPromptBuilder` remplace les balises `{{ELEVE}}` (classe, façon d'apprendre préférée, objectif, matières difficiles) et `{{NOTION}}` (notion, chapitre, maîtrise de l'élève et de chaque prérequis).

Pour vérifier le tuteur après une modification du prompt, avec une clé dans `.env` et le seed chargé :

```bash
dotnet run --project src/Backend/MonProfAI.Api -- tutor-eval
```

La commande joue une séance sur 3 notions du seed (fractions en 4ème, Thalès en 3ème, équations avec un compte sans profil). Un élève simulé répond faux, puis juste, demande qu'on fasse son exercice, puis part hors sujet. Un correcteur IA vérifie chaque réponse du tuteur, et un rapport Markdown est écrit. Elle appelle l'API payante : compter quelques centimes par passage.

### Changer de fournisseur

Tout le code passe par l'interface `IAiChatService` (`MonProfAI.Application`). Pour changer de fournisseur, il suffit d'écrire une autre implémentation à côté de `AnthropicChatService` (`MonProfAI.Infrastructure/Ai`) et de l'ajouter dans `AiSetup` (`MonProfAI.Api/Ai`) sous un nouveau nom de `Provider`.

## 📦 Dépendances principales

### Backend
- `MediatR` - Pattern CQRS
- `FluentValidation` - Validation
- `Entity Framework Core` - ORM
- `JWT Bearer` - Authentification
- `BCrypt` - Hachage de mots de passe

### Frontend
- `React 18` - Framework UI
- `React Router` - Navigation
- `Zustand` - State management
- `TailwindCSS` - Styling
- `Axios` - HTTP client
- `Vite` - Bundler

## 🧪 Tests

```bash
# Tests backend
cd src/Backend
dotnet test

# Tests frontend
cd src/Frontend
npm test
```

## 📊 Base de données

PostgreSQL avec EF Core migrations.

### Schéma principal

- **Users** - Utilisateurs (étudiants, professeurs, admins)
- **Courses** - Cours
- **Lessons** - Leçons/contenus
- **UserCourses** - Inscriptions et progression
- **LearnerProfiles** - Profil apprenant (classe, matières difficiles, objectif, façon d'apprendre)
- **NotionMasteries** - Niveau de maîtrise d'une notion par un élève

### Référentiel des notions

Le programme scolaire est découpé en **matières → chapitres → notions**, avec un graphe de prérequis entre notions. La maîtrise d'un élève (`NotionMasteries`) pointe vers une notion de ce référentiel.

```mermaid
erDiagram
    Subjects ||--o{ Chapters : "contient"
    Chapters ||--o{ Notions : "contient"
    Notions ||--o{ NotionPrerequisites : "requiert (NotionId)"
    Notions ||--o{ NotionPrerequisites : "est requise par (PrerequisiteNotionId)"
    Notions ||--o{ NotionMasteries : "maîtrisée par"
    Users ||--o{ NotionMasteries : "a"

    Subjects {
        uuid Id PK
        varchar64 Code UK "ex. maths"
        varchar128 Name "ex. Mathématiques"
    }
    Chapters {
        uuid Id PK
        uuid SubjectId FK
        int SchoolLevel "0 = 6ème ... 6 = Terminale"
        varchar256 Title
        int Order "> 0"
    }
    Notions {
        uuid Id PK
        uuid ChapterId FK
        varchar256 Title
        varchar500 ShortDescription "facultatif"
        int Order "> 0"
    }
    NotionPrerequisites {
        uuid NotionId PK, FK
        uuid PrerequisiteNotionId PK, FK
    }
    NotionMasteries {
        uuid Id PK
        uuid UserId FK
        uuid NotionId FK
        float MasteryScore
        int AttemptCount
    }
```

| Table | Rôle | Contraintes principales |
|-------|------|-------------------------|
| `Subjects` | Matière (ex. maths) | `Code` unique |
| `Chapters` | Chapitre d'une matière pour une classe | Unicité (`SubjectId`, `SchoolLevel`, `Order`), `Order > 0` |
| `Notions` | Notion à maîtriser dans un chapitre | Unicité (`ChapterId`, `Order`), `Order > 0` |
| `NotionPrerequisites` | `NotionId` dépend de `PrerequisiteNotionId` | Clé primaire composite, une notion ne peut pas être son propre prérequis |
| `NotionMasteries` | Maîtrise d'une notion par un élève | Unicité (`UserId`, `NotionId`) |
| `Conversations` | Séance d'un élève avec le tuteur, sur une notion ou libre | Supprimée avec l'élève (`CASCADE`), notion protégée (`RESTRICT`) |
| `Messages` | Message d'une conversation (rôle `0` = élève, `1` = tuteur) | Supprimé avec la conversation (`CASCADE`) |
| `Exercises` | Énoncé saisi par un élève, rattaché à une notion (statut `0` = à résoudre, `1` = en cours, `2` = résolu) | Supprimé avec l'élève (`CASCADE`), notion protégée (`RESTRICT`), énoncé ≤ 4000 caractères |
| `ExerciseHints` | Indice débloqué (niveau 1 à 4) | Unicité (`ExerciseId`, `Level`), niveau entre 1 et 4, supprimé avec l'exercice (`CASCADE`) |
| `ExerciseAttempts` | Réponse proposée par l'élève, avec le verdict et le retour du modèle | Supprimée avec l'exercice (`CASCADE`) |
| `ExerciseResults` | Bilan d'un exercice terminé : indices utilisés, réponses proposées, réussite, date, maîtrise avant et après | Un seul par exercice (unicité `ExerciseId`), compteurs ≥ 0, maîtrises entre 0 et 1, supprimé avec l'exercice (`CASCADE`) |

**Règles de suppression** : le référentiel est protégé. On ne peut pas supprimer une matière qui a des chapitres, un chapitre qui a des notions, une notion encore requise par une autre ou une notion déjà travaillée par un élève (`RESTRICT`). Supprimer une notion supprime seulement ses propres liens de prérequis (`CASCADE`).

`SchoolLevel` reprend l'énumération du profil apprenant : 0 = 6ème, 1 = 5ème, 2 = 4ème, 3 = 3ème, 4 = 2nde, 5 = 1ère, 6 = Terminale.

> Les noms de tables suivent la convention EF Core du projet (PascalCase au pluriel) : `subjects` → `Subjects`, `notion_prerequisites` → `NotionPrerequisites`, etc.

### Données de test (seed)

Une commande remplit la base avec des données de test. Elle applique d'abord les migrations, donc elle marche aussi sur une base vide.

```bash
# PostgreSQL doit tourner (docker compose up -d postgres)
dotnet run --project src/Backend/MonProfAI.Api -- seed
```

Si l'API tourne dans Docker (`docker compose up -d`), lance plutôt le seed dans le conteneur :

```bash
docker compose exec backend dotnet MonProfAI.Api.dll seed
```

Le seed contient :

- la matière **Mathématiques** avec les chapitres et notions de **6ème** et **5ème** (cycle 3 et début du cycle 4), de **4ème** et **3ème** (programme du cycle 4, réparti selon les repères annuels de progression), de **2nde**, de **1ère** (spécialité) et de **Terminale** (spécialité et maths expertes, dont les nombres complexes), et des prérequis entre notions, y compris du lycée vers le collège, par exemple *Forme trigonométrique d'un nombre complexe* → *Module et argument* → *Cosinus et sinus d'un réel* ;
- le début du collège (**6ème** et **5ème**) pour les autres matières du questionnaire : Français, Histoire-Géographie (avec l'EMC en 6ème), Anglais, *Sciences et technologie* en 6ème, puis SVT, Physique-Chimie et Technologie en 5ème. Les autres classes de ces matières ne sont pas encore détaillées ;
- des élèves fictifs.

| Email | Mot de passe | Profil |
|-------|--------------|--------|
| `ines.4e@monprofai.test` | `Eleve2026!` | 4ème, questionnaire rempli, en difficulté sur les fractions |
| `hugo.3e@monprofai.test` | `Eleve2026!` | 3ème, prépare le brevet, à l'aise en 4ème et découvre la 3ème |
| `lina.terminale@monprofai.test` | `Eleve2026!` | Terminale, maths expertes, découvre les nombres complexes |
| `noah.sixieme@monprofai.test` | `Eleve2026!` | 6ème, matières : Mathématiques, Français, SVT (donc *Sciences et technologie*) |
| `sacha.nouveau@monprofai.test` | `Eleve2026!` | Nouveau compte, questionnaire d'accueil pas encore rempli |
| `adam.2nde@monprofai.test` | `Eleve2026!` | 2nde, bloqué sur les fonctions par une lacune de 3ème |
| `claire.parent@monprofai.test` | `Eleve2026!` | Compte parent, suit Adam et Lina |
| `marc.parent@monprofai.test` | `Eleve2026!` | Compte parent, suit Inès |
| `admin@monprofai.test` | `Eleve2026!` | Administrateur : statistiques sur `/admin` |

La commande peut être relancée autant de fois que voulu : elle ne crée pas de doublons. Chaque ligne est retrouvée par sa clé naturelle (code de matière, classe et position du chapitre, position de la notion, email…) et mise à jour. Les comptes de test reprennent donc leur état d'origine, et les autres données de la base ne sont pas modifiées.

> Le seed refuse de tourner hors de l'environnement `Development`, car ces comptes ont un mot de passe public.

## 📊 Espace administrateur

Réservé aux comptes actifs ayant le rôle Admin. Trois pages : **Statistiques** (`/admin`), **Comptes** (`/admin/comptes`) et **Journal** (`/admin/journal`).

### Comptes

- **Liste** de tous les comptes, avec recherche par nom ou email, filtre par rôle et par statut, et pour chacun sa dernière activité, ses messages et le coût de l'IA sur 30 jours.
- **Fiche d'un compte** : activité (séances, messages, exercices, flashcards, coût de l'IA), matières, parents ou enfants liés, titres des dernières séances (jamais leur contenu), et l'historique des actions des admins sur ce compte.
- **Actions** :
  - modifier le nom et l'email (l'email doit rester unique) ;
  - définir un nouveau mot de passe, ou en générer un provisoire, affiché une seule fois ;
  - désactiver (plus de connexion possible, rien n'est effacé) puis réactiver ;
  - déconnecter partout ;
  - supprimer définitivement le compte et toutes ses données, en retapant son email pour confirmer ;
  - créer un compte élève ou parent (l'élève remplira le questionnaire à sa première connexion).
- **Les sessions suivent immédiatement** : un nouveau mot de passe, une désactivation, « déconnecter partout » ou une suppression coupent les sessions ouvertes du compte dès la requête suivante (le serveur vérifie le compte à chaque requête).
- **Garde-fou** : un admin ne peut ni désactiver ni supprimer son propre compte, il reste donc toujours au moins un admin.
- **Journal** : chaque action est enregistrée (table `AdminAuditEntries`) avec l'admin, la date et le détail ; jamais de mot de passe. Une entrée reste même après la suppression du compte.

### Statistiques

La page `/admin` montre, sur les 30 derniers jours : les élèves actifs (au moins un message à Paul), les séances par jour (une conversation travaillée ce jour-là), et le coût de l'IA par jour et par modèle.

- **Devenir administrateur** : le rôle ne se choisit jamais à l'inscription. En production, on le donne à un compte existant dans la base :
  ```sql
  UPDATE "Users" SET "Role" = 2 WHERE "Email" = 'ton.email@exemple.fr';
  ```
- **Coût** : chaque appel à l'IA est enregistré (table `AiUsages`) avec ses tokens et son coût, calculé au moment de l'appel. Les prix de Claude Opus 5.5 et Sonnet 5.5 sont connus du code ; pour un autre modèle (OpenAI, voix ElevenLabs…), ajoute son prix dans la configuration, en dollars par million de tokens (ou de caractères pour une voix) :
  ```json
  "Ai": { "Prices": { "gpt-5.5": { "Input": 0, "Output": 0, "CacheRead": 0 }, "eleven_v4_turbo": { "Characters": 0 } } }
  ```
  Sans prix, les appels sont comptés mais pas leur coût, et la page le signale. La dictée (transcription) est facturée à la durée d'audio, que l'appli ne mesure pas : elle n'est que comptée.

## 🚢 Déploiement

### Production

1. **Build Docker:**
```bash
docker build -f infra/docker/Dockerfile.api -t monprofai-api:latest .
```

2. **Variables d'environnement requises:**
- `ConnectionStrings__DefaultConnection`
- `JwtSettings__Secret` (changez cette valeur!)
- `ASPNETCORE_ENVIRONMENT`

3. **Déploiement:**
- Heroku, Railway, Azure, AWS, etc.

## 📝 Prochaines étapes

1. [ ] Ajouter les tests unitaires
2. [ ] Implémenter système de cours/leçons
3. [ ] Ajouter système de quiz/évaluations
4. [ ] Intégration avec IA pour recommandations
5. [ ] Dashboard professeur
6. [ ] Système de notifications

## 🤝 Contribution

Créez une branche, faites vos modifications, et créez une pull request.

## 📄 Licence

MIT

## 📧 Support

Pour toute question: cherifganema@gmail.com
