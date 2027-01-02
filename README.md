# LingoHop

[![CI](https://github.com/illalinalli/lingo-hop/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/illalinalli/lingo-hop/actions/workflows/ci.yml)

A Telegram Mini App for learning English: flashcards, and conversation practice with friends.

**Try it live: [t.me/lingohop_bot/learn](https://t.me/lingohop_bot/learn)**

The user opens the mini app from Telegram, creates decks, fills them with cards
(word → translation) and goes through an "I remember / I don't" quiz with a progress
bar, XP and a streak.

The implementation follows the `BunnyLingo.dc.html` mockup — **without the rabbit and
the shop** (those are left for the next iteration). The pet panel is replaced by a
progress panel: level, XP to the next level and the daily goal.

---

## Features

- Decks: create, rename, set an emoji, delete, reset progress.
- Cards: add, edit, delete; a word is unique within a deck.
- Lesson: cards are ordered new → weak → learned, answered with "I remember / I don't".
  A card counts as learned after 3 correct answers in a row.
- Friends: search, requests and invite links.
- Conversations: talk with 1–3 friends around one phone and get a transcript split by
  speaker - from a recording, or live as you speak. The audio itself is never stored.
- Progress: XP and level, daily goal, streak by calendar days, statistics in the profile.

---

## Stack

| Layer | Technologies |
|---|---|
| Backend | ASP.NET Core 10, Controllers, REST, EF Core 10, PostgreSQL, OpenAPI + Swagger UI |
| Frontend | Angular 21 (standalone, signals, zoneless), SCSS |
| Speech | Deepgram speech-to-text (recorded and live), SignalR for the live stream |
| Auth | Telegram Mini App `initData` (HMAC-SHA256), no passwords or sessions |

---

## How the project is organised

### Backend — Clean Architecture + DDD

```
Api → Application → Domain
         ↑
   Infrastructure
```

```
server/
├── LingoHop.Domain/          # business rules: User, Deck, StudySession, Friendship,
│                             # ConversationSession, TutorSession aggregates
├── LingoHop.Application/     # use cases and DTOs
├── LingoHop.Infrastructure/  # PostgreSQL, Telegram, Deepgram adapters
├── LingoHop.Api/             # REST API, live hub and composition root
└── LingoHop.Tests/           # unit tests
```

### Frontend — Angular, feature-based

```
domain → application → infrastructure
                ↓
             features
```

```
client/src/app/
├── domain/          # models and ports
├── application/     # use cases
├── infrastructure/  # HTTP repositories, SignalR gateway
├── core/            # config, telegram, interceptors, shared state
├── features/        # shell, home, decks, study, friends, conversation, profile
└── shared/ui/       # presentational primitives
```

State is signals: every feature has its own store, the shared `LearnerStore` lives in
`core/`. Ports are bound to adapters in `app.config.ts`. Each feature is loaded as its
own lazy chunk.

### Authentication

There is no password. Telegram gives the mini app a signed `initData` string; the client
sends it with every request as `Authorization: tma <initData>`, and the server verifies
the HMAC-SHA256 signature and the freshness of `auth_date`. The user is created
automatically on the first `GET /api/users/me`.

For development without a bot there is `Telegram:AllowDevelopmentFallback` (in
`Development` only): requests without `initData` are attributed to a test user, and the
`X-Dev-Telegram-Id: 123` header switches between test accounts.

---

## Running locally

**1. Database.** PostgreSQL is required:

```bash
psql -U postgres -c "CREATE ROLE lingohop LOGIN PASSWORD 'lingohop';" -c "CREATE DATABASE lingohop OWNER lingohop;"
```

Or via Docker: `docker compose up -d db`. The development connection string is already
in `server/LingoHop.Api/appsettings.Development.json`.

**2. API:**

```bash
dotnet run --project server/LingoHop.Api
```

Migrations are applied on startup. API: `http://localhost:5198`, Swagger: `/swagger`.

**3. Client:**

```bash
npm --prefix client start
```

`http://localhost:4200`. The dev server proxies `/api` and `/hubs` to `http://localhost:5198`
(`client/proxy.conf.json`), so CORS is not involved in development.

**Transcription (optional).** Conversations need a Deepgram API key; without one the rest of
the app works and transcription answers "not set up":

```bash
dotnet user-secrets set "Deepgram:ApiKey" "<your key>" --project server/LingoHop.Api
```

In production, set the `Deepgram__ApiKey` environment variable.

**Tutor.** A voice tutor: the learner talks, the tutor answers out loud and shows corrections. In
development (`Tutor:UseFake`) test parts stand in for the two services that cost money, until you
switch those on: the test AI model only repeats what it heard, and the test recognizer hears that you
speak, not what. Elsewhere the tutor is available only with both services. `Tutor:LearnerDailyMinutes`
and `Tutor:AppDailyMinutes` limit how long it can be talked to a day.

Outside development nobody can talk to it until you say who: `Tutor:AllowedTelegramIds` lists Telegram
ids, as the variables `Tutor__AllowedTelegramIds__0`, `Tutor__AllowedTelegramIds__1` and so on, and
`Tutor:OpenToEveryone` opens it to all.

The voice is [Kokoro](https://huggingface.co/hexgrad/Kokoro-82M), run by
[sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx). It is free (both Apache 2.0), works without the
internet and sends nothing anywhere. It needs about 600 MB of memory and its files in
`models/kokoro` (350 MB, not in Git). Without them the tutor hums. To download them, from the
repository root:

```powershell
mkdir models/kokoro
curl.exe -L -o models/voice.tar.bz2 https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/kokoro-multi-lang-v1_0.tar.bz2
curl.exe -L -o models/numbers.tar.bz2 https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/english-tn.tar.bz2
tar.exe -xf models/voice.tar.bz2 -C models/kokoro --strip-components 1 --exclude "*/dict" --exclude "*/espeak-ng-data"
tar.exe -xf models/numbers.tar.bz2 -C models/kokoro --strip-components 1 english-tn/english_tn.fst
```

Voice, speed and processor threads are set in `Tutor:Kokoro`.

A small server has no room for it. There the tutor can speak with
[Deepgram Aura](https://developers.deepgram.com/docs/tts-models) instead. **This costs money for every
character it says**, so it has its own switch, `Tutor:DeepgramVoice:Enabled`, and uses the Deepgram key
from above. Then Kokoro is not loaded, and the tutor's words go to Deepgram as well.

To really understand the learner it can listen with [Deepgram Flux](https://developers.deepgram.com/docs/flux/quickstart).
**This costs money for every minute of a conversation**, also while nobody speaks, so it has its own
switch and a saved key alone does not turn it on. With the key from above:

```bash
dotnet user-secrets set "Tutor:Deepgram:Enabled" "true" --project server/LingoHop.Api
```

Set it to `false` to stop. Recordings are kept out of Deepgram's training (`AllowTraining`).

Answers and corrections can come from [Claude Haiku 5.5](https://platform.claude.com/docs/en/about-claude/models/overview).
**This costs money for every turn**, so it has its own switch too. The key comes from the
[Claude Console](https://platform.claude.com/):

```bash
dotnet user-secrets set "Tutor:Claude:ApiKey" "YOUR_CLAUDE_API_KEY" --project server/LingoHop.Api
dotnet user-secrets set "Tutor:Claude:Enabled" "true" --project server/LingoHop.Api
```

**New migration:**

```bash
dotnet ef migrations add MigrationName --project server/LingoHop.Infrastructure --startup-project server/LingoHop.Api --output-dir Persistence/Migrations
```

---

## Tests

```bash
dotnet test LingoHop.slnx
npm --prefix client test -- --watch=false
```

One check is left out of these, because it asks the real Claude and **costs about a cent**: 33 example
sentences, to see if it finds the mistakes and leaves good English alone. It needs the Claude key:

```bash
dotnet test server/LingoHop.Tests --filter "FullyQualifiedName~CorrectionEvaluation" --logger "console;verbosity=detailed" -- xUnit.Explicit=only
```

The server tests cover the domain rules, Telegram sign-in, learner registration, recorded
conversations and the tutor; they need no database or network. The client tests cover the turn-taking cue
and the data mapping. CI runs both on every pull request.

---

## REST API

Full description — Swagger UI: `http://localhost:5198/swagger`.

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/users/me` | current user (+ registration on first run) |
| PUT | `/api/users/me/daily-goal` | change the daily goal |
| GET | `/api/decks` | list decks |
| POST | `/api/decks` | create a deck (optionally with cards) |
| GET | `/api/decks/{deckId}` | deck with its cards |
| PUT | `/api/decks/{deckId}` | rename / change emoji |
| DELETE | `/api/decks/{deckId}` | delete a deck |
| POST | `/api/decks/{deckId}/reset-progress` | reset progress for a deck |
| POST | `/api/decks/{deckId}/cards` | add a card |
| PUT | `/api/decks/{deckId}/cards/{cardId}` | edit a card |
| DELETE | `/api/decks/{deckId}/cards/{cardId}` | delete a card |
| POST | `/api/study-sessions` | start a lesson (or resume an unfinished one) |
| GET | `/api/study-sessions/{sessionId}` | read a lesson |
| POST | `/api/study-sessions/{sessionId}/grades` | "I remember / I don't" for a card |
| POST | `/api/study-sessions/{sessionId}/complete` | finish a lesson early |
| DELETE | `/api/study-sessions/{sessionId}` | cancel a lesson without a reward |
| GET | `/api/users/search?q=` | find learners by name, username or Telegram id |
| GET | `/api/friends` | friends and pending requests |
| POST | `/api/friends/requests` | send a friend request |
| POST | `/api/friends/requests/{requestId}/accept`, `/decline` | answer a request |
| DELETE | `/api/friends/{userId}` | remove a friend |
| GET | `/api/friends/invite` | my invite link |
| POST | `/api/friends/invite/regenerate` | replace my invite link |
| POST | `/api/friends/invite/accept` | accept the invite the app was opened from |
| GET | `/api/conversations` | list my conversations |
| POST | `/api/conversations` | start a conversation with friends |
| GET | `/api/conversations/{sessionId}` | a conversation with its transcript |
| POST | `/api/conversations/{sessionId}/audio` | send the recording to transcribe (max 25 MB) |
| PUT | `/api/users/me/english-level` | English level the tutor speaks at, A1–C2 |
| GET | `/api/tutor` | whether the tutor is available, talking time left today |
| GET | `/api/tutor/sessions` | my conversations with the tutor |
| POST | `/api/tutor/sessions` | start a conversation on a topic |
| GET | `/api/tutor/sessions/{sessionId}` | what was said, with corrections |
| DELETE | `/api/tutor/sessions/{sessionId}` | delete a conversation |
| SignalR | `/hubs/tutor` | talk with the tutor by voice |
| GET | `/health`, `/health/ready` | liveness / readiness |

Live transcription uses a SignalR hub instead: `/hubs/live-conversation?sessionId=…`.

All lesson endpoints return `{ session, learner }`, so after every answer the client
immediately gets the current XP, streak and daily goal status — without a second request.

---

## Intentionally not implemented

- The pet rabbit, its moods, feeding and the accessory shop — as requested.
- Coins: they belong to the pet economy, so there is XP only.
- A ready-made starter dictionary — decks are created by the user.
