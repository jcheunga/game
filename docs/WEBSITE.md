# Public website

The marketing site, privacy policy, terms and support page live in `site/` and
are served by Cloudflare, as a Worker with static assets, separately from the
game server. The site stays up when the API host is down, which matters
because the stores link to its privacy, support and account-deletion pages.
There is no JavaScript in the pages, no cookies and no analytics; the only
third-party request is Google Fonts.

| Path | What it is |
| --- | --- |
| `site/site.json` | Launch values: domain, publisher name, studio name and type, support email, governing law, effective date, store links |
| `site/src/` | Page templates, images, icons, `robots.txt`, `sitemap.xml`, `security.txt` |
| `site/src/_partials/` | Shared head, navigation and footer |
| `scripts/tools/build_site.py` | Renders `site/src` into `site/dist` and checks links, anchors, images, sitemap and page heads |
| `site/dist/` | Build output (not committed), uploaded as the Worker's static assets |
| `site/worker.js` | The Worker: redirects `www.` to the bare domain, fills in `/challenge/<code>` pages, adds the security and cache headers |
| `scripts/release/deploy_site.sh` | Strict build, then `wrangler deploy` with the domain from `site.json`; `--dev` previews locally |

Pages: `/`, `/support`, `/privacy`, `/terms`, plus a `404.html` for unknown paths.

## Preview locally

```sh
python3 scripts/tools/build_site.py --serve
```

This builds with visible placeholders for any unset value and serves
http://localhost:8000 with the same clean URLs Cloudflare uses (`/privacy` serves
`privacy.html`). To run the real Worker locally, headers and challenge links
included, use `scripts/release/deploy_site.sh --dev` (http://localhost:8787). `./scripts/verify_all.sh` and CI run the same build without
`--serve`, so a broken link or missing image fails verification.

## Go-live checklist

1. **Fill in `site/site.json`.** The deploy refuses to build the site until
   every field below is set:
   - `domain`: the bare hostname, for example `crownroad.kettlefort.com`.
   - `legal_name`: the full legal name of whoever publishes the game. For now
     that's you as an individual (decided 2026-12-16, see
     [LAUNCH_CHECKLIST.md](LAUNCH_CHECKLIST.md) section 1), spelled exactly as
     the stores show the seller. It appears in the footer, in the terms, and
     as the data controller in the privacy policy.
   - `trading_name` (optional): the registered business name, `Kettlefort`. When
     set, the footer, the terms, the privacy policy's contact and the home
     page's structured data name the publisher as "Kettlefort, operated by
     Jason Cheung"; the data controller stays `legal_name`. The name is
     registered with ASIC ([LAUNCH_CHECKLIST.md](LAUNCH_CHECKLIST.md)
     section 2); use only a registered name here. Names can't
     contain `< > & " { }`.
   - `publisher_type`: `individual` (set) or `company`. With `individual` and
     no `trading_name`, the privacy policy and terms introduce the publisher
     as "an individual developer" and the home page's structured data marks
     the publisher as a Person; with a `trading_name`, the studio is an
     Organization whose founder is `legal_name` (a company: its legal name). Switch it to `company`, with the company's `legal_name`, when a
     company takes the game over.
   - `support_email`: a monitored inbox. It receives player support, data
     deletion requests and security reports, and is published in
     `/.well-known/security.txt`.
   - `governing_law`: the Australian state you live in, for example
     `New South Wales, Australia`.
   - `effective_date`: `YYYY-MM-DD`, the day the privacy policy and terms apply.
   - `admob_publisher_id`: the AdMob publisher ID (the release preflight needs it),
     `pub-` and 16 digits. The build then publishes `/app-ads.txt`, which AdMob
     checks before serving ads ([store/ADS.md](store/ADS.md)).
2. **Have the privacy policy and terms reviewed.** They were written from what
   the code does today (see "Keeping the privacy policy true" below), not by a
   lawyer. Check them against the markets you launch in and your age rating.
3. **Put the domain on Cloudflare.** Create a free Cloudflare account and add
   the domain as a zone (registering it with Cloudflare Registrar does this
   for you; otherwise change the registrar's nameservers to the two Cloudflare
   gives you). The site lives on the subdomain `crownroad.kettlefort.com`, so
   the zone is `kettlefort.com` (registered with Cloudflare Registrar in
   December 2026) and other games can get their own subdomains later. Don't
   add a record for the site's hostname: the deploy creates it. The API's
   record (for example `crownroad-api.`, pointing at the game server) goes
   in the same zone, set to **DNS only** (grey cloud) so Caddy keeps issuing
   its own certificate and the room relay's WebSockets go straight to the
   host.
4. **Deploy.** Install Node.js, then run `scripts/release/deploy_site.sh`. It
   builds the site with `--strict` and runs Wrangler (pinned in the script),
   which asks you to sign in to Cloudflare in the browser the first time; in
   CI, set `CLOUDFLARE_API_TOKEN` instead. It attaches the domain to the Worker as a
   custom domain (plus `www.` when the domain is a bare domain such as
   `example.com`, not for a subdomain), and Cloudflare issues the
   certificates.
   Rerun it after any site change. It's independent of the game server, so
   the site can go live before the server exists, as soon as the store
   consoles need its privacy URL.
5. **Check it's live.**

   ```sh
   curl -sI https://crownroad.kettlefort.com/ | grep -iE '^(HTTP|content-security-policy|strict-transport)'
   curl -s  https://crownroad.kettlefort.com/.well-known/security.txt
   curl -s -o /dev/null -w '%{http_code}\n' https://crownroad.kettlefort.com/does-not-exist   # 404
   ```

   Then paste the home page URL into a link-preview checker, such as the
   debugger of a social network you post on, to confirm the share card
   (`/assets/img/og.jpg`) appears.
6. **Store listings.** Use these URLs in App Store Connect and Play Console:

   | Field | URL |
   | --- | --- |
   | Marketing / website URL | `https://<domain>/` |
   | Support URL | `https://<domain>/support` |
   | Privacy policy URL | `https://<domain>/privacy` |
   | Play Console data-deletion URL | `https://<domain>/support#delete-data` |

7. **Search.** Add the domain to Google Search Console and submit
   `https://<domain>/sitemap.xml`.
8. **When a store goes live,** add its listing URL under `links` in
   `site.json` (`app_store`, `google_play`, `web_play`) and redeploy. The
   home page switches from "Coming to Android and iPhone" to "Available on
   Android and iPhone" and links each store that has a listing; one without
   a listing yet is named as plain text. Both launch platforms are always
   named, since iPhone follows Android shortly. The web is named only once
   `web_play` is set.

## Keeping the privacy policy true

`/privacy` describes current behaviour, and some of it depends on server
configuration. Update the page in the same change if any of these move:

| Statement | Where it is enforced |
| --- | --- |
| Analytics deleted after 30 days, live race updates after 24 hours, player reports and crash reports after 90 days | `server/StaleDataCleanup.cs` |
| Sessions stop working after 30 days; only a hash of the token is stored; expired and revoked session rows are kept until a deletion request | `server/SessionAuth.cs`, `server/StaleDataCleanup.cs` (no session cleanup) |
| Sign-in keeps the email address (email sign-in) or the provider's account ID only; Google's email is checked and dropped; Apple is asked for no name or email; unfinished sign-ins expire after 10 minutes; Game Center signature hashes after 20 | `server/AccountAuth.cs` |
| Play Games signs in automatically on Android unless progress is at risk; signing out stops it | `TryAutoSignIn` in `scripts/core/PlatformSignIn.cs` |
| Guests register their player ID and nickname whenever the server is reachable | `OnServerReachable` in `scripts/core/AccountSignIn.cs` |
| Challenge and daily leaderboards show player IDs; room scoreboards show player IDs and nicknames | `ChallengeLeaderboard`, `DailyLeaderboard`, `RoomScoreboard`, `RoomDirectory` in `server/Endpoints.cs` |
| Google and Apple purchase tokens kept only as a one-way fingerprint (Stripe's payment ID is stored as is); purchases limited to 10 an hour | `server/Endpoints.cs`, `server/StorePurchaseVerification.cs` |
| Hashed IPs for rate limiting expire after about a minute | `server/RateLimitStore.cs` |
| API access logs and the server's request logs (with player IDs) rotate (5 × 20 MB per container) | `caddy` and `crownroad-server` logging options in `server/docker-compose.production.yml` |
| No website access logs | Workers Logs off (`"observability": { "enabled": false }` in the config `scripts/release/deploy_site.sh` writes); Cloudflare receives visitors' IPs, as the policy says |
| Analytics off until the player opts in | `scripts/core/AnalyticsService.cs`, and the Privacy section of the Account tab in `scripts/ui/SettingsMenu.cs` (there is no first-run prompt) |
| Crash reports off until a separate opt-in; withdrawing analytics discards queued events | `scripts/core/CrashReporter.cs`, `AnalyticsService.cs`, and the Account tab in `scripts/ui/SettingsMenu.cs` |
| Cloud saves exclude session credentials, server settings and consent choices; restores preserve the current device's identity and choices | Shared `scripts/core/CloudSavePrivacy.cs`, `CloudSaveService.cs`, `GameState.cs`, `server/Endpoints.cs`; schema migration 5 in `server/Database.cs` scrubs existing rows |
| No third-party analytics or ad SDKs | `Game.csproj`, `addons/`, `android/plugins/`, `ios/plugins/` |
| The player ID is shown under Records & replay on the multiplayer screen | `scripts/ui/MultiplayerMenu.cs` |
| When a player asks Apple for a refund, Apple is told only that the purchase was delivered, that the player agreed and that there was no free sample; never for a deleted account; nothing until `APPLE_IAP_SEND_CONSUMPTION_INFO=1`. `/terms` section 3 says the same | `server/AppStoreConsumption.cs` |

Adding an SDK, a new data type, a new processor, or a website analytics tool
means updating the policy and its effective date before release.

The 2026-09-30 privacy changes require a new analytics choice from players who
accepted the old inaccurate "anonymous / no personal information" notice.
Crash reporting remains separately disabled until enabled in Settings. The
local checks are documented in [PRODUCTION_LAUNCH.md](PRODUCTION_LAUNCH.md).
Before deploying this policy, complete the migration/backup steps in
[DEPLOYMENT.md](DEPLOYMENT.md); old database backups may still contain raw
session credentials. Publisher details, legal review and actual store privacy
declarations remain release gates. Draft store declarations, built from the
same audit as the policy, are in
[STORE_PRIVACY_ANSWERS.md](STORE_PRIVACY_ANSWERS.md); update both together.

## Challenge links

The game's **Copy share link** gives `https://<domain>/challenge/CH-04-PRS-4821`.
`site/worker.js` serves those through `site/src/challenge.html`, which holds
two blocks between `<!--challenge:valid-->` and `<!--challenge:invalid-->`
markers. The Worker keeps the first, with `[[code]]` filled in, when the
address matches the code format, and the second ("this link is incomplete")
otherwise, so nothing else from the address reaches the page. The pages allow
no scripts, which is why the Worker fills it in. `build_site.py --serve`
doesn't run the Worker, so it shows both blocks; `deploy_site.sh --dev` shows
the real page.

Opening the game straight from a link would also need a native plugin on
each platform to pass the link into the game, plus the
`apple-app-site-association` and `assetlinks.json` files; none of that is
built yet.

## Handling deletion requests

Players delete their account in the game: Settings → Account → Delete
account. When a request arrives by email instead, confirm the requester
controls the account, then delete it with `POST /admin/support/delete-account`,
which runs the same code as the in-app button. The steps are under "Account
deletion request by email" in [store/SUPPORT_PLAYBOOK.md](store/SUPPORT_PLAYBOOK.md).

## Fonts

The pages load Alegreya, Alegreya Sans SC and Grenze Gotisch from Google Fonts,
which the privacy policy discloses. To remove that third-party request,
download the WOFF2 files into `site/src/assets/fonts/`, replace the Google
Fonts `<link>` in `site/src/_partials/head.html` with `@font-face` rules in
`site.css`, and remove `fonts.googleapis.com`/`fonts.gstatic.com` from the
website Content-Security-Policy in `site/worker.js`. Then update the "This
website" paragraph of the privacy policy.
