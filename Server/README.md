# CatchFish server

The authoritative backend: it owns the game config and every player's profile. The client sends
actions ("buy this gear", "complete this quest", "this run ended with these fish", "claim today's reward");
the server checks them against the config, changes the profile, saves it and returns it. The client never
uploads a profile, and the game can't run without a server.

C++17, [cpp-httplib](https://github.com/yhirose/cpp-httplib), [nlohmann/json](https://github.com/nlohmann/json),
SQLite and [PicoSHA2](https://github.com/okdshin/PicoSHA2). CMake downloads all of them on the first configure,
so all you need is CMake, a C++ compiler and OpenSSL (for the HTTPS calls to Google): `libssl-dev` on Debian,
`brew install openssl` on a Mac.

| File | What it does |
|-|-|
| `src/main.cpp` | Options, the dev key, starting the HTTP server |
| `src/GameApi.cpp` | Routes the game uses: sign-in, config, profile, player actions |
| `src/DevApi.cpp` | `/dev/…` routes for the team: live config, players |
| `src/GameRules.cpp` | The rules below, and checking a config before it goes live |
| `src/Accounts.cpp` | Guest and Google sign-in, sessions |
| `src/GoogleAuth.cpp` | The calls to Google: the sign-in page's address, trading the code for the account |
| `src/Content.cpp` | The live config: loaded from the database, seeded from `content/game_config.json` |
| `src/Experiments.cpp` | A/B test validation and per-variant reports |
| `src/Storage.cpp` | SQLite tables and their migrations |
| `src/Model.h` | C++ copies of the client's `GameConfig`, `GameState` and `RunResult` |
| `content/game_config.json` | The config a new database starts with |
| `site/` | The public home page and privacy policy, served by Caddy (Google requires them for sign-in) |
| `CatchFish.postman_collection.json` | Every request, ready for Postman |

## Build and run

```bash
cmake -S Server -B Server/build -DCMAKE_BUILD_TYPE=Release
cmake --build Server/build
CATCHFISH_DEV_KEY=<a long random key> Server/build/catchfish-server
```

| Option | Default |
|-|-|
| `--host <address>` | `127.0.0.1`: only this machine (and Caddy on it) can connect. `0.0.0.0` accepts other devices directly, over plain HTTP |
| `--port <n>` | `8080` |
| `--db <path>` | `Server/catchfish.db` (delete it to wipe all players and the live config) |
| `--config <path>` | `Server/content/game_config.json`. Read only when the database has no config yet |
| `--public-url <url>` | `http://localhost:<port>`. Where players' browsers reach the server, for Google's redirect |

`CATCHFISH_DEV_KEY` (an environment variable, at least 16 characters) turns on the dev API. Without it every
`/dev/…` request answers 404. Make one with `openssl rand -hex 32`. It's the only thing protecting the dev API.

`CATCHFISH_GOOGLE_CLIENT_ID` and `CATCHFISH_GOOGLE_SECRET` turn on Google sign-in (see Accounts and sessions);
without them `/auth/google/begin` answers 503 `google_off`. `CATCHFISH_GOOGLE_AUTH_URL` and
`CATCHFISH_GOOGLE_TOKEN_URL` replace Google's endpoints, for testing against a stand-in.

## Connecting the client

`RootScope.prefab` → **Backend** → **Server Url**:

- the hosted server: `https://fish.thevals.ru:1337` (the default);
- a server on the same machine as the editor: `http://localhost:8080`.

Android builds refuse plain `http://`, so builds always use the hosted address.

## Accounts and sessions

A **player** has **identities**, the ways they sign in, and **sessions**, the bearer token every game request
carries. Identities are guests (one per device) and Google accounts (at most one per player).

1. On first launch the client calls `POST /auth/guest` and gets a `guestSecret` (kept on the device) and a session.
2. On later launches it signs in with the secret: `POST /auth/guest/login` → a new session.
3. Sessions last 30 days. On `session_expired` the client signs in again with the secret.
4. If the server doesn't know the secret (`invalid_credentials`), the client does **not** quietly make a new player:
   the startup screen says so and offers Retry or "Start as new player". A server started on the wrong database
   would otherwise lose every player that connected to it.

**Google sign-in** runs through the server, so it works the same on every platform: the game only opens a
browser and waits.

1. The game makes a random `loginSecret` and calls `POST /auth/google/begin`. With a session, the Google account
   will be added to that player ("link"); without one, it signs in as whoever has the account (or a new player).
   It gets a `loginId` and Google's sign-in `url`, and opens the url in the system browser.
2. Google sends the browser back to `<public url>/auth/google/callback`. The server trades the code for the
   account's ID token with the client secret (straight from Google over HTTPS, so the token's signature isn't
   checked; its audience, issuer and expiry are), links or finds the player, and shows a page saying to go back.
3. Meanwhile the game polls `POST /auth/google/finish` with the `loginId` and `loginSecret`:
   `{ "status": "pending" }` until the callback, then a session. If the Google account already belongs to another
   player, it gets 409 `identity_taken`; with `"switchPlayer": true` it signs in as that player instead.
4. When the device ends up as another player (switch, or a sign-in without link), the reply has a `guestSecret`:
   a new guest identity of that player, which the device keeps instead of its old one.

A sign-in can be collected once and only with its `loginSecret`, and expires after 10 minutes. Whoever started it
gets the session, so a player who finishes a sign-in link someone else sent them signs that person in; the game
never asks players to open links from others.

Guest secrets and session tokens are 256-bit random values. The database stores only their SHA-256, so a copy
of it doesn't let anyone sign in.

## Live config and the dev API

The config lives in the database, not in a file the server reads at startup. `GET /config` serves the current
one with a `version`, and the dev API changes it without a restart:

- every change is checked as a whole (ids unique, every quest and resource id it mentions exists, the gear the
  game needs is there, the daily track has at least one day, plus every combination of experiment variants) and
  refused with `invalid_config` and the reason if anything is off; the config in use stays as it was;
- each accepted change bumps `version`;
- players pick up changes on their next request: a quest with `"autoStart": true` opens for everyone who hasn't
  done it, and a deleted quest disappears from players' open quests. The client reads the config once at startup,
  so it shows a change after a restart.

**Feature flags** (`features` in the config: `school`, `home`, `dailyRewards`, `shop`; missing = `true`) turn whole systems
on or off without a client update. When a flag is `false`, the server refuses its actions with `403 feature_off`
(and the school stops accruing unpaid time), and the client hides its UI.

**A/B tests (`experiments`)** let you test config changes on a split of players:

- Each experiment has an `id` (letters, digits, `-`, `_`, up to 64 chars) and at least two `variants`, each with
  `id`, `weight` (0–1,000,000, at least one variant > 0) and `config` (an RFC 7386 JSON merge-patch applied on top
  of the base config: objects merge, arrays and primitives replace).
- Up to 64 combinations across running experiments; every combination is built and validated when the config changes.
- New players and existing players on their next request are enrolled randomly by weight into any experiment they
  aren't in yet (or whose variant disappeared). `GET /config` with `Authorization: Bearer <sessionToken>` returns
  the config with that player's variants applied (and `experiments` stripped); without a session it returns the base
  config.
- Ending an experiment (`DELETE /dev/config/experiments/{id}`) puts everyone back on the base config, while players'
  profiles keep their assigned `experiments` so `GET /dev/experiments/{id}` reports still work.

Import `CatchFish.postman_collection.json` into Postman, then set the collection variables `baseUrl` and `devKey`.
"Create guest" and "Sign in as guest" store the session for the player requests.

## Deploying (fish.thevals.ru)

The server runs on the Debian 12 laptop that also hosts Foundry (`foundry.thevals.ru:30000`).
[Caddy](https://caddyserver.com) serves HTTPS on public port 1337 and passes requests to the server, which only
listens on `127.0.0.1:8080`. Caddy gets the Let's Encrypt certificate and renews it by itself.

```
phone ──https──▶ router :1337 ──▶ laptop: Caddy :1337 ──http──▶ catchfish-server 127.0.0.1:8080
```

**1. DNS and router** (once)

**2. Build the server** (on the laptop)

```bash
sudo apt install build-essential cmake git libssl-dev
git clone --filter=blob:none --sparse https://github.com/theval-s/CatchFish.git ~/CatchFish
cd ~/CatchFish
git sparse-checkout set Server
cmake -S Server -B Server/build -DCMAKE_BUILD_TYPE=Release
cmake --build Server/build
```

The sparse checkout only fetches the server, not the Unity project and its art.

**3. The dev key, and the server as a service** that starts at boot and restarts if it crashes:

```bash
echo "CATCHFISH_DEV_KEY=$(openssl rand -hex 32)" > ~/.config/catchfish.env
chmod 600 ~/.config/catchfish.env
mkdir -p ~/.config/systemd/user
cp ~/CatchFish/Server/catchfish.service ~/.config/systemd/user/
systemctl --user daemon-reload
systemctl --user enable --now catchfish
sudo loginctl enable-linger $USER
```

For Google sign-in, add the Web client's id and secret from the Google Cloud console to the same file:

```bash
echo "CATCHFISH_GOOGLE_CLIENT_ID=<client id>" >> ~/.config/catchfish.env
echo "CATCHFISH_GOOGLE_SECRET=<client secret>" >> ~/.config/catchfish.env
systemctl --user restart catchfish
```

The service passes `--public-url https://fish.thevals.ru:1337`, so Google's redirect URI is
`https://fish.thevals.ru:1337/auth/google/callback`; register exactly that in the console.

`enable-linger` keeps your user's services running without a login. Logs: `journalctl --user -u catchfish -f`.
Check: `curl http://127.0.0.1:8080/time`. If something else already uses 8080 there, add `--port` to `ExecStart`
in the service file and change the Caddyfile to match.

**4. Caddy**

```bash
sudo apt install caddy
```

Copy the public pages where Caddy can read them (it runs as its own user and can't see your home folder):

```bash
sudo mkdir -p /var/www/catchfish
sudo cp ~/CatchFish/Server/site/* /var/www/catchfish/
```

Replace everything in `/etc/caddy/Caddyfile` with the blocks below. The default file serves a welcome page on
port 80, which would become public once that port is forwarded.

```
# The game API, on its own port.
fish.thevals.ru:1337 {
	reverse_proxy 127.0.0.1:8080
}

# The public pages, on the standard HTTPS port: the home page and the privacy policy Google sign-in links to.
fish.thevals.ru {
	root * /var/www/catchfish
	try_files {path}.html {path}
	file_server
}
```

The pages need port 443 forwarded to the laptop as well (next to 1337 and 80, see step 1). On the Google Cloud
console's Branding page, the home page is `https://fish.thevals.ru` and the privacy policy is
`https://fish.thevals.ru/privacy`. After editing a page in `site/`, copy it to `/var/www/catchfish` again.

Then `sudo systemctl reload caddy` and watch `journalctl -u caddy -f` for "certificate obtained successfully".
If a firewall (ufw) is on, allow ports 80, 443 and 1337.

**5. Check from outside** (a phone on mobile data): `https://fish.thevals.ru:1337/time`.

**Updating**

```bash
cd ~/CatchFish && git pull && cmake --build Server/build && systemctl --user restart catchfish
```

The database is migrated on start (see Database). A changed `content/game_config.json` doesn't reach a
running database: upload it with "Replace config" in Postman. Players and the live config live in
`~/CatchFish/Server/catchfish.db`: copy it while the service is stopped to back it up.

Anyone who finds the address can create guest players. That's fine for a course demo; the server caps request
bodies at 256 KB.

## Docker

An alternative to steps 2–3 above: `Server/Dockerfile` builds the server from source in a Debian 12 image.
Run these from the repo root:

```bash
docker build -t catchfish-server Server
docker run -d --name catchfish --restart unless-stopped -p 127.0.0.1:8080:8080 -v catchfish-data:/data --env-file ~/.config/catchfish.env catchfish-server
```

- `127.0.0.1:8080` keeps the port off the network, and Caddy reaches it exactly as it reaches the native server.
  Without the `127.0.0.1:`, Docker opens 8080 to everyone and bypasses ufw.
- Players and the live config live in the `catchfish-data` volume and survive rebuilds.
- After `git pull`, build again, then `docker rm -f catchfish` and run again. Logs: `docker logs -f catchfish`.

## API

JSON everywhere, camelCase field names, the same shapes as the client's `GameConfig` and `GameState`.
Times are ISO 8601 UTC strings (`2026-11-03T12:00:00.000Z`). Give every POST a body, `{}` at least:
cpp-httplib waits 5 s for a body when there's no `Content-Length`.

Everything except `/config`, `/time`, `/auth/guest…` and `/auth/google…` needs `Authorization: Bearer <sessionToken>`.

| Method | Path | Body | Returns |
|-|-|-|-|
| `GET` | `/config` | | `GameConfig` with `version` (with a session, the player's experiment variants applied; without one, the base config) |
| `GET` | `/time` | | `{ "now": time }` |
| `POST` | `/auth/guest` | | `{ "guestSecret", "playerId", "sessionToken", "expiresAt" }`: a new player |
| `POST` | `/auth/guest/login` | `{ "guestSecret": string }` | `{ "playerId", "sessionToken", "expiresAt" }` |
| `POST` | `/auth/logout` | | `{}`; this session stops working |
| `POST` | `/auth/google/begin` | `{ "loginSecret": string }` (32+ chars), session optional | `{ "loginId", "url" }` |
| `GET` | `/auth/google/callback` | `?code&state` from Google | An HTML page for the browser |
| `POST` | `/auth/google/finish` | `{ "loginId", "loginSecret", "switchPlayer": bool }` | `{ "status": "pending" }`, or `{ "status": "done", "playerId", "sessionToken", "expiresAt", "email", "guestSecret" }` |
| `GET` | `/account` | | `{ "playerId", "google": email \| null }` |
| `GET` | `/profile` | | `GameState` |
| `POST` | `/gear/buy` | `{ "gearId": string }` | `GameState` |
| `POST` | `/shop/buy` | `{ "packId": string }` | `GameState` |
| `POST` | `/quests/complete` | `{ "questId": int }` | `GameState` |
| `POST` | `/runs/start` | | `GameState` with `activeRun` set |
| `POST` | `/runs/complete` | `{ "runId": string, "shotFish": { fishId: count }, "shockedFish": { fishId: count }, "bittenBy": fishId \| null }` | `GameState` with `activeRun` null |
| `POST` | `/daily/claim` | | `GameState` |
| `POST` | `/energy/refill` | | `GameState` with full energy |
| `POST` | `/school/hire` | `{ "classId": string }` | `GameState` |
| `POST` | `/school/student` | `{ "classId": string }` | `GameState` |
| `POST` | `/home/upgrade` | `{ "objectId": string, "useGems": bool }` | `GameState` |
| `POST` | `/home/levelup` | `{ "objectId": string }` | `GameState` |
| `POST` | `/profile/nickname` | `{ "nickname": string }` | `GameState` |

Dev API, every request with the header `X-Dev-Key: <key>`:

| Method | Path | Body | What it does |
|-|-|-|-|
| `GET` | `/dev/config` | | The live config with its `version` |
| `PUT` | `/dev/config` | the whole config | Replaces it |
| `PUT` | `/dev/config/daily` | `{ "utcOffsetHours", "days": [ { resourceId: amount } ] }` | Replaces the daily track |
| `PUT` | `/dev/config/quests/{id}` | a quest (its `id` comes from the path) | Adds the quest or replaces it |
| `DELETE` | `/dev/config/quests/{id}` | | Removes it; refused while another quest or `startingQuests` points at it |
| `PATCH` | `/dev/config/features` | `{ "school"?: bool, "home"?: bool, "dailyRewards"?: bool, "shop"?: bool }` | Merge-patches feature flags without touching the rest |
| `PUT` | `/dev/config/experiments/{id}` | `{ "variants": [ { "id", "weight", "config" } ] }` | Adds or replaces an experiment (id comes from the path) |
| `DELETE` | `/dev/config/experiments/{id}` | | Ends the experiment; players keep their variant for reports |
| `GET` | `/dev/experiments` | | Reports for every running experiment (players, runs, quests, currencies, day-1 retention) |
| `GET` | `/dev/experiments/{id}` | | Report for one experiment (also works after it has ended) |
| `GET` | `/dev/players?limit=50` | | Recently active players: id, nickname, dates, runs, `dr` |
| `GET` | `/dev/players/{id}` | | Their `GameState` |
| `PUT` | `/dev/players/{id}/experiments/{id}` | `{ "variant": string }` | Puts a player in a specific variant (takes effect on next `/config` fetch) |
| `PUT` | `/dev/players/{id}` | a `GameState` | Replaces it: GET, edit, PUT back |

The config changes answer with the new config. Errors come back as `{ "error": code, "message": text }`:

| Status | `error` | When |
|-|-|-|
| 400 | `bad_request` | Malformed JSON or a missing field |
| 400 | `unknown_gear`, `unknown_quest`, `unknown_fish`, `unknown_class`, `unknown_home_object`, `unknown_pack` | The id isn't in the config |
| 400 | `invalid_nickname` | The nickname breaks the rules (see Rules); `message` says which |
| 400 | `invalid_run` | The run's results aren't possible with its gear (see Rules) |
| 400 | `invalid_config` | A dev change would break the config; `message` says how |
| 401 | `unauthorized` | No session token, or an unknown one |
| 401 | `session_expired` | The session is over 30 days old: sign in again |
| 401 | `invalid_credentials` | No player has this guest secret |
| 401 | `google_failed` | The Google sign-in was cancelled or refused; `message` says why |
| 400 | `login_expired` | The Google sign-in is older than 10 minutes |
| 409 | `identity_taken` | The Google account belongs to another player; `message` is its email |
| 503 | `google_off` | The server has no Google client configured |
| 403 | `forbidden` | Wrong or missing `X-Dev-Key` |
| 403 | `feature_off` | That system (`school`, `home`, `dailyRewards`, `shop`) is turned off in `features` |
| 404 | `not_found` | Unknown path, player or quest; or the dev API is off |
| 409 | `gear_maxed` | The gear is already at its max level |
| 409 | `not_enough_resources` | The price or the quest's requirements aren't covered |
| 409 | `quest_not_active` | The quest isn't open for this player |
| 409 | `no_active_run` | `runId` isn't the player's current run |
| 409 | `already_claimed` | Today's daily reward is already taken |
| 409 | `not_enough_energy` | Less energy than a run costs |
| 409 | `energy_full` | Energy is already full |
| 409 | `tutor_hired` | The class already has its tutor |
| 409 | `no_tutor` | Students need the class's tutor first |
| 409 | `class_full` | The class has `maxStudents` already |
| 409 | `home_maxed` | The home object is at its top level |
| 409 | `steps_full` | This level's steps are done; it needs a level-up |
| 409 | `steps_not_full` | Level-up before the level's steps are done |
| 409 | `quests_not_done` | Level-up before the level's `prerequisiteQuests` are completed |

## Rules

- **New player**: the profile starts with the config's `startingQuests` and auto-start quests open,
  everything else at zero.
- **Every request with a profile** first brings it up to date with the config and the time: auto-start quests
  the player hasn't done are opened, open quests that no longer exist are dropped, energy regenerates,
  the school pays out, and a profile without a nickname gets a random one (`Fisher` and four digits).
- **Nickname** (`player.nickname`): the spaces around it are trimmed, then it must be 3–16 characters of English
  letters, digits, spaces, `_` and `-`, with no two spaces in a row. Nicknames aren't unique and can be changed
  any time for free.
- **Energy** (`energy` in the config: `max`, `regenMinutes`, `runCost`, `refillGems`): a profile starts full.
  Below `max`, one point comes back every `regenMinutes` after `energy.updatedAt`; at `max` the timer stops,
  and the run that spends from full restarts it. Refill: spends `refillGems` gems and fills it up.
- **Buy gear**: the level must be below `maxLevel` and `dr` must cover `baseCost * costGrowth^level`.
  Spends `dr`, raises the level.
- **Shop** (`shop` in the config): a pack costs `gems` and pays its `rewards`, the same resource map as the
  daily track (but never `gems`). Nothing is remembered about the purchase: it only moves the currencies.
- **Complete quest**: the quest must be active and every requirement covered. Spends the requirements,
  moves the quest to `completed` and opens the quests in `unlocksId`.
- **School** (`school` in the config: `offlineCapMinutes`, `classes`). Hiring a class's tutor costs `tutorCost`;
  each student costs `studentCost * studentCostGrowth^students` (rounded like gear), up to `maxStudents`, and needs
  the tutor. Every whole minute since `school.lastTransactionAt`, each class with a tutor launders
  `launderBase + launderPerStudent * students` `dr` into `lr` and earns `repPerStudent * students` `rep`.
  Only the `dr` the player has can be laundered. At most `offlineCapMinutes` count between two requests.
- **Home objects** (`home` in the config: objects with `levels`, plus `lrPerGem`). An object starts at level 0;
  its last level is the top one. Upgrade: spends the level's `progressCost` in `lr` and adds a step, up to
  `requiredProgressSteps`. With `useGems`, when `lr` is short, all the `lr` is spent and the rest costs
  `ceil(missing / lrPerGem)` gems. When the steps are done and the level's `prerequisiteQuests` are completed,
  the object goes up a level (steps back to 0) right away; otherwise level-up waits for the quests.
- **Start run**: spends `runCost` energy, then records `activeRun`: an id, the start time, and the line length and hook capacity
  at the current gear levels. A new start replaces a run that was never completed.
- **Complete run**: the client reports which fish were shot, not how much they were worth. The server
  checks the run, then adds the fish values to `dr` (never below 0), collectible fish to `fishCollection`,
  and counts the run in `runsCompleted`. Fish with a `kind`:
  - `eel`: the fish already on the hook when it was hooked are reported in `shockedFish` and pay `value / 2`
    (integer division);
  - `shark`: takes the hook with the whole catch. The run reports it in `bittenBy` with no `shotFish`, and the
    shark's (negative) `value` is the fine;
  - `bomb`: blows up the fish around it when shot; those just aren't reported.

  The checks, since the minigame itself runs on the client:
  - `runId` is the active run;
  - every fish exists, and no deeper than the line could reach (5 m margin);
  - no more fish than the hook's capacity, no shark among them, no more shocked fish than shot;
  - `bittenBy` is a shark the line could reach, and then nothing was shot;
  - the run lasted at least 2 seconds.
- **Daily reward**: one claim per calendar day, where the day starts at midnight `utcOffsetHours` from UTC
  (+3 = Moscow). The claim gives `days[daily.nextDay]` and moves `nextDay` on; after the last day it goes back
  to the first. Missed days cost nothing: the next claim gives the next day in the track. If the track gets
  shorter, `nextDay` wraps around it.

## Database

| Table | Rows |
|-|-|
| `players` | `id`, `profile` (the `GameState` as JSON), `created_at`, `updated_at` |
| `identities` | `provider` (`guest` or `google`), `subject` (guest: the SHA-256 of the secret; Google: the account id), `player_id`, `label` (the Google email) |
| `google_logins` | Google sign-ins in progress: `id` (also the OAuth state), the login secret's SHA-256, the player to link, `status`, the result; deleted when collected or expired |
| `sessions` | `token_hash` (SHA-256), `player_id`, `created_at`, `expires_at`; expired ones are deleted at sign-in |
| `content` | One row: the live config as JSON and its `version` |

`PRAGMA user_version` holds the schema version, and `Storage::Migrate` upgrades older databases on start.
Version 1 came from the first server, where a token in `players` was the whole account: each token became a
guest secret, so clients that kept it still sign in (the client moves its old `CatchFish.ServerToken` over).
Version 2 added `google_logins` and `identities.label`.
