# ParkingApp Backend

A peer-to-peer parking marketplace API where users find parking spaces and land owners rent out their empty spaces. Built with ASP.NET Core 10, Clean Architecture, and PostGIS for geospatial queries.

## Change Log

### 2026-12-10 (2) — Parking charge rule APIs (preview), rate calculator init

- **Parking charge rules**, the first page under Settings: one rule per facility and vehicle type. Price slabs ("up to 30 min: NPR 50") plus an optional charge for every started block after the last slab ("then NPR 50 per started hour"). Routes under `/backoffice/settings/parking-charge-rules`: `init` (vehicle types, presets), `facilities` (picker), list, get, create, update, delete, and `quote` (prices an unsaved rule for a live preview). Client users only see their own provider's facilities. Permissions `ParkingChargeRules` List/View/Add/Edit/Delete. Migration `AddParkingChargeRules`. **Preview only:** bookings, walk-ins and the gate still charge the flat per-hour price.
- **Rate calculator** gains `GET /backoffice/settings/rate-calculator/init` for its dropdowns, and clearer messages for out-of-range options.
- The Settings routes now use named handlers, so Swagger lists them all under BackOfficeSettingsApi. The settings cache's start-up load is capped at 5 seconds, so a slow database can't hold up start-up.

### 2026-12-10 — BackOffice Settings APIs (preview: not used by operations yet)

- **Settings menu** is now a parent with **Default Values**, **Rate Calculator** and **Job Status**. The old Settings View/Edit permissions became Default Values View/Edit, so existing roles keep their access; Rate Calculator View and Job Status View are new. Migration `AddSettingsAndJobRuns` adds the `SystemSettings` and `JobRuns` tables.
- **Default values CRUD:** `GET/PUT /backoffice/settings/default-values`, `DELETE /backoffice/settings/default-values/{key}` (reset to default). It covers Parkwo's bank account, prices per hour, payment holds, booking limits, gate grace periods, payout rules, area per vehicle, upload limits, near-me radius, OTP limits and the flat platform fee. Values are validated, audit-logged and cached per process. **Preview only:** bookings, gate, payouts, uploads and OTP still read their configuration (`ParkwoPricing__*`, `Pass__*`, `Payouts__*` and so on). The responses say so (`appliesToOperations: false`). The switch-over comes once the BackOffice screens are done and tested.
- **Rate calculator:** `POST /backoffice/settings/rate-calculator/calculate` splits a price into gateway fee, tax, Parkwo's cut and the owner's share. It starts from any one of the price, the owner's share or Parkwo's share, and returns per-rupee effects, break-even prices and chart points. Nothing is saved.
- **Job status:** `GET /backoffice/settings/jobs`, read-only. Each background job now records its schedule and every run (the `JobRuns` table). Schedules and reminder timings stay in `Jobs__*` env vars.

### 2026-12-08 — File storage on Amazon S3 with presigned links

- Files stay in the **same S3 bucket** with the same keys and credentials. The storage client is now the AWS SDK (`AWSSDK.S3`), and the open `/{bucket}/{key}` pass-through route is removed, so the bucket no longer needs to be publicly readable.
- Every file a client sees is a **presigned GET link** made per request by `IImageUrlResolver` (default 60 minutes, `S3:PresignedUrlExpiryMinutes`). Signing is local, so lists cost no extra S3 calls. Mobile apps should cache images by object key, not by the full link, since the link changes on each request.
- New uploads store only the **object key** (`license-images/<id>.png`). Existing rows that hold a full URL keep working: `StorageKeys.ToKey` takes everything from the known folder on, whatever host or bucket the old URL names. No database migration.
- **Config renamed, values unchanged:** section `S3` with the same keys as before (`Endpoint`, `AccessKey`, `SecretKey`, `Bucket`, `UseSsl`, `Region`), so env vars become `S3__Endpoint`, `S3__AccessKey`, `S3__SecretKey`, `S3__Bucket`, `S3__UseSsl`, `S3__Region` (compose: `S3_*` in `.env`). `Region` is optional and read from an AWS endpoint. `PublicBaseUrl` is no longer used; links are signed for the bucket itself.

### 2026-11-30 (2) — NestSMS OTP in Production, BackOffice SMS/OTP test console

- Production OTP delivery now calls NestSMS over HTTPS with a verified OTP template (`message_type: otp`, variables `otp` / `app_name`). A failed send cancels the OTP row and returns 502; Development and Staging keep `ConsoleOtpSender` and `devCode`, so no SMS is bought outside Production.
- New **SMS / OTP** BackOffice menu (View / Add) with `GET /backoffice/sms/config`, `GET /backoffice/sms/balance`, `GET /backoffice/sms/status/{id:guid}`, `GET /backoffice/sms/dlr/{campaignId:guid}?limit=&offset=` and `POST /backoffice/sms/send`. Every call uses the single `Sms:NestSms:ApiKey`, the same key as rider OTPs; the console has no environment check. Status uses `message_id` / `batch_id`; the provider never returns a usable `job_id`.
- Config: `Sms:NestSms:ApiKey` and `Sms:NestSms:TemplateId` are required at startup only in Production; the same key enables the BackOffice console in any environment. Env vars: `NESTSMS_BASE_URL`, `NESTSMS_API_KEY`, `NESTSMS_TEMPLATE_ID`, `NESTSMS_APP_NAME`, `NESTSMS_SENDER_ID`.
- Migration `SeedSmsOtpBackOfficeMenu`.

### 2026-11-30 — Major-event notifications, booking end reminders, BackOffice campaigns

- **Notifications for major user actions:** organization / provider / facility / license submission, booking cancellation, withdrawal request / cancellation and settled overstay payments now queue a notification in the same save as the action. Owner-facing messages go only to the individual or organization owner, never organization members.
- **Booking end reminders** at 15, 10 and 5 minutes before the paid window ends, then a "time ended" warning using `Pass:OverstayGraceMinutes`. Stages are stamped on the booking, so a restart or a missed tick cannot send the same warning twice.
- **BackOffice broadcasts:** new **Notifications** menu (List / View / Add / Edit) and routes under `/backoffice/notifications/campaigns` to create, list, schedule, send now and cancel campaigns. Audiences cover all users, providers (owners), gate staff, facility staff, selected users and selected staff. A nullable `ScheduledAtUtc` means immediate when absent.
- **Grouped multicast:** the fan-out job resolves campaigns into notification rows and the push job sends a campaign in one Firebase multicast per group of up to 500 devices; per-token results decide each inbox row's status, and dead tokens are removed.
- Migrations `AddNotificationCampaignsAndBookingReminderStages`, `SeedNotificationsBackOfficeMenu`, `AddNotificationCampaignId`. Tests 429.

### 2026-11-22 (2) — Owner withdrawals, secrets out of appsettings

- **Owner withdrawals** (full flow under [Owner withdrawals](#owner-withdrawals)). Registration now requires `payoutFrequency` (1 Weekly, 2 Monthly; existing providers default to Monthly). New owner routes under `/parking-providers/{providerId}`: `GET earnings`, `POST withdrawals`, `GET withdrawals`, `POST withdrawals/{id}/cancel`, `PUT payout-frequency`. New BackOffice routes: `GET /backoffice/withdrawals[?status=]`, `GET /backoffice/withdrawals/{id}`, `PUT …/approve`, `PUT …/reject`, `PUT …/mark-paid`, `PUT …/mark-failed`, and `PUT /backoffice/parking-providers/{id}/payout-account/verify`. New BackOffice menu **Withdrawals** (List / View / Edit), linked to SuperAdmin automatically at start-up.
- **`ParkingApp.Job`** gains an hourly withdrawal job: Approved → Processing → bank → SentToBank (or Failed), then emails a receipt with the earnings breakdown for every Paid request.
- **Secrets are no longer in any appsettings file.** See [Secrets](#secrets). The API and the job refuse to start, naming the missing key, when a required secret is absent. `docker-compose.yml` now reads its passwords and keys from `.env`.
- Migration `AddWithdrawalRequestsAndPayoutFrequency`. Tests 391.

### 2026-11-22 — Review eligibility, owner live panel, payout accounts, background jobs

- **Who can review.** `POST /facilities/{id}/reviews` now refuses (403) the lot's individual owner and every member of its owning organization, and anyone without at least one stay there that was paid (completed payment) and closed at the exit gate (`Completed`). The one-review-per-rider rule is unchanged.
- **`GET /facilities/{id}/live-status`** (owner or owning-org members only): per vehicle type `capacity`, `occupied` (parked now), `reserved` (paid, not arrived, window in the next hour), `onHold` (unpaid 5-minute holds) and `available` — the same next-hour window the rider map uses, so both see one number. Plus revenue for today, this month and all time: `grossNpr`, `platformFeeNpr`, `providerEarningsNpr`, `paidBookings`, counted from completed gateway payments only (bookings + overstay), bucketed by `paidAtUtc`.
- **Payout account.** `POST /parking-providers` now requires `payoutAccount: { bankName, branchName?, accountName, accountNumber }` — all rider money lands in Parkwo's account and this is where the owner's share is sent. `PUT /parking-providers/{providerId}/payout-account` adds or changes it (individual owner / org Owner only). Any change of bank, name or number clears `PayoutAccountVerifiedAtUtc`, so payouts wait for BackOffice to re-verify rather than follow a hijacked login. Lists show the number masked (last 4 only). Providers registered earlier have no account until they add one.
- **New project `ParkingApp.Job`** (background jobs, own process, `Dockerfile.job`). It reuses `AddInfrastructure`, so it needs the API's configuration keys (`ConnectionStrings`, `Jwt`, `S3`, `Email`). First job: **birthday emails**, daily at `Jobs:BirthdayEmail:RunAt` (default 08:00 Kathmandu), catching up on start-up if that time has passed. `Users.LastBirthdayGreetingYear` makes re-runs safe; 29 Feb birthdays are greeted on 28 Feb in non-leap years. Needs a real `Email:Provider` to actually send; with none set it only logs.
- Migration `AddReviewRulesPayoutAccountAndBirthdayGreeting` (payout columns on `ParkingProviders`, `LastBirthdayGreetingYear` on `Users`). Tests 380.

### 2026-11-21 — Rider app backing: booking list, active booking, saved places, simpler vehicles

- **Vehicles no longer depend on licenses.** `POST /vehicles` needs only `vehicleType` (Two/Four wheeler) plus name, plate, brand, model and colour. `vehicleCategory` is optional (nullable column); if an older client still sends one it must agree with the type. The "verified license must cover this category" 409 is gone.
- **App booking hold is 5 minutes** (`CreateBookingCommand.HoldMinutes`). Walk-in holds stay at 10.
- **`GET /bookings`**: the rider's own bookings, `?scope=1` upcoming (soonest first) / `?scope=2` history (newest first) / omitted = all, with `page`/`pageSize` (max 50). Each item carries the effective status (a lapsed unpaid hold reads `Expired`), local times, entry/exit, `overstayDue` and `totalPaidNpr`.
- **`GET /bookings/active`**: `current` (parked → paid and not ended → live unpaid hold) and `unsettledOverstay` (the debt that blocks new bookings), for the Home and Bookings cards.
- **Saved places** (`SavedParkings` table): `GET /saved-parkings/list`, `POST /saved-parkings` `{ facilityId }` or `{ freeParkingId }` (idempotent: saving twice returns the same id), `DELETE /saved-parkings/{savedId}` (404 if it is not the rider's bookmark). Paid lots and free parkings are both supported; a check constraint enforces exactly one target and a rider saves a place once.
- **Fix:** editing a BackOffice role (`PUT /backoffice/roles/{id}`) threw "LINQ expression could not be translated" while writing the audit entry — the permission lookup filtered on an in-memory entity collection. It now filters on a materialised id list.
- Migration `AddSavedParkingsAndOptionalVehicleCategory`. Tests 373 (+18), including SQL-translation checks that build queries against the Npgsql provider without a database.

### 2026-10-23 — Acknowledging a walk-in payment is the entry

- **A walk-in no longer scans in.** The rider is standing at the barrier with the staff member who took the money, so `POST /walkins/{id}/verify-payment` now admits the vehicle: it records `EnteredAtUtc` against that staff member and starts the measured stay. Scanning the photographed pass on the way in was a second gate action that could only fail — a photo that would not read, a phone with no camera — at the one moment the rider had already parked.
- **The paid window is re-anchored to the acknowledgement.** New `Booking.ActivateWalkIn` sets the entry timestamp and moves `EndsAtUtc` to entry + the hours the rider bought, so "two hours" is two hours of parking rather than two hours counted from when the desk started typing. The exit prices any overstay from the same anchor.
- **The photographed QR is an exit pass.** `GET /walkins/{id}/pass` refuses a walk-in whose payment is settled but not yet acknowledged (`409`), because acknowledgement is what records entry; issuing it earlier would hand over a token the gate would read as an *entry*. App riders are unchanged — they still scan in and out.
- No migration (no schema change). Build + tests pass (342, +3).

### 2026-10-20 — Email delivery moves to an HTTP API (Render blocks SMTP)

- **SMTP does not work on Render, and no setting fixes it.** Render drops outbound traffic to ports **25, 465 and 587** on every plan, as an anti-spam policy with no opt-out. The failure is a silent packet drop rather than a rejection, so `SmtpClient` hangs in the TCP handshake until the timeout fires and reports `SmtpException: The operation has timed out` with a stack trace that never reaches TLS or authentication — visibly a hung relay or a bad credential, actually the platform refusing to carry the traffic. HTTPS on 443 is not blocked.
- **New `ResendEmailSender`** behind the existing `IEmailSender` seam: `POST https://api.resend.com/emails`, Bearer auth, plain text, From/FromName/Reply-To, its own timeout through the cancellation token. A non-2xx is read and thrown with the API's own message (`domain is not verified`, `API key is invalid`), which is what makes a failure diagnosable without log access. Nothing in the staff flows moved — `StaffPasswordDelivery`, create, resend and reset only ever talk to `IEmailSender`.
- **`EmailSettings.Provider` picks the transport** (`Resend` | `Smtp`, case-insensitive). No provider → the console sender, so local development is unchanged; a **bare `Email:Host` is still read as `Smtp`**, so a deployment configured before this change keeps sending rather than being silently demoted to logging. A provider with a required setting missing (`From`, `ApiKey`, `Host`) and an unrecognised provider name are both **startup errors** — a typo must not quietly look like "not configured". New `Email:ReplyTo`, since a verified-domain sender is a `noreply@` address nobody reads.
- **Resend needs a DNS-verified sender.** `Email:From` must be on a domain verified in the Resend account (SPF + DKIM), which is why a `gmail.com` address cannot be used there — Resend will not send as a domain it cannot prove the customer controls. `SmtpEmailSender` is kept rather than deleted: on a host that permits outbound submission it is the simpler path.
- Build + tests pass (339, +4, covering the Resend branch, the legacy bare-host branch, a missing API key and an unrecognised provider).

### 2026-10-20 — Staff password emails actually send (config-gated SMTP)

- **`IEmailSender` had only ever logged.** `ConsoleEmailSender` was registered unconditionally, so a staff member created on a deployed server got a `201` and never received the generated password — which, being stored only as a hash, was recoverable solely from the server's own logs (and, where `Elastic:Url` is set, from Elasticsearch). New `SmtpEmailSender` delivers over SMTP, selected by config in the same shape as Khalti: `Email:Host` **and** `Email:From` → SMTP; neither → the console sender (local development needs no mail server); exactly one of the two → **startup error**, because a half-configured server must not silently drop generated passwords back into the logs. Settings in `EmailSettings` (`Email__*` env vars, `SMTP_*` passthrough in compose).
- **A failed send no longer costs the account, and a resend recovers it.** The staff row is created first and the email attempted afterwards; `POST /backoffice/staff` reports the outcome inline as `passwordEmailSent` rather than failing the request, because an undelivered password is precisely what the new **Resend Invite** (`PUT /backoffice/staff/{id}/resend-invite`) is for — and recreating the same person would only be refused as a duplicate email. A resend generates a **new** password, since the original exists solely as a hash and cannot be re-sent; it is legal only while the invite is outstanding (`409` once the staff member has set their own password, where a reset is the right action instead). This replaces the rollback behaviour: a delivery failure used to return 502 and delete the row, which made a wrong email address, a cold relay or a typo cost the whole staff record.
- **No new state was needed for the button.** Its visibility rule is `MustChangePassword == true` — shown while the account is still on a Parkwo-generated secret, hidden from the first login onward, which is exactly the "invite outstanding" condition. That flag is now returned on `GET /backoffice/staff` rows as well as the detail record, so a stranded invite is visible in the list. No migration.
- `SmtpEmailSender` sends plain text, one message per call, and logs only recipient and subject; it carries its own timeout through the cancellation token, since `SmtpClient.Timeout` does not apply to the async send. Delivery failures are logged, never thrown.
- **Rider OTP transport.** The code still comes back as `devCode` on `POST /auth/send-otp` in Development (`Otp:ExposeDevCode`, forced off outside Development). Production sends it through NestSMS with a verified template, and `devCode` is absent. No email is involved in booking.
- Build + tests pass (335, +3, covering the registration guard and both config branches).

### 2026-10-19 — Rider endpoints registered in DI; enum query params are numbers, not strings

- **The three new rider queries are now actually registered.** `GetFacilityAvailabilityQueryHandler`, `GetBookingInitQueryHandler` and `GetPublicFacilityDetailQueryHandler` — and their three validators — were added without the hand-written `services.AddScoped` lines in `Infrastructure/DependencyInjection.cs`. They compiled and unit-tested green (tests build the handler directly), but every one of those endpoints 500'd at runtime with `No service for type 'IRequestResultHandler`2[…]' has been registered`. This repo registers handlers by hand rather than by assembly scan, which is exactly how it slipped through.
- **Guard against it recurring:** new `DependencyInjectionTests` reflects over the Application assembly and fails if *any* handler or validator has no registration in `AddInfrastructure`. The wiring can now only drift in one direction — the test says which type is missing.
- **`vehicleType` is a typed enum on the rider endpoints.** `GET /facilities/nearby`, `GET /facilities/{facilityId}/availability` and `GET /facilities/{facilityId}/detail` bind it as `VehicleTypeEnum?` — send `1` or `2`. The hand-rolled `int.TryParse` + `Enum.IsDefined` blocks are gone; an out-of-range number is now caught by the query validator's `IsInEnum()` and returns the same `{ "Errors": [...] }` 400 body as any other validation failure, and an unparseable value (e.g. `vehicleType=abc`) is rejected by model binding with a 400. The wire format is unchanged — clients were already sending `vehicleType=1`.
- Build + tests pass (332, +1).

### 2026-10-19 — Parking no longer requires a driving license

- **The booking-time license gate is gone.** `CreateBookingCommand` no longer requires a `Verified`, unexpired driving license whose categories cover the vehicle — a rider with a vehicle and a free space now books and pays unblocked. `LicenseGate` and its tests are deleted. There was no separate license check in the payment path, so booking was the only place to lift.
- The **entity, submission API and BackOffice queue are untouched**: `DrivingLicense`, `POST /licenses`, `GET /licenses`, `GET /licenses/init` and `GET/PUT /backoffice/licenses…` all stay, and licenses are still reviewed. They are now **record-only** — groundwork for a future ride-rental feature, not a parking requirement.
- `POST /vehicles` still rejects (409) a category the holder's *verified* license does not cover, **when one exists**; a rider with no license is unaffected. Kept deliberately — it only fires against a license that was already uploaded, so it never forces one. It is the one remaining license tie in the parking path.
- Build + tests pass (331).

### 2026-10-19 — Window-scoped availability + booking availability grid

- **Availability is now a window, not an instant.** Every feed (`GET /facilities/nearby`, owner `GET /facilities` and `GET /facilities/{id}`) answers "how many spaces are free for *this* window" and subtracts only bookings that **overlap** it — the same `ConsumesCapacity` + `Overlaps` rule the booking gate applies. Map pins report **`[now, now + 1h)`** (the minimum paid stay, `BookingPricing.MinBillableHours`), so a stay booked 4–5 PM leaves the pin green at 3 PM and turns it red only inside the last hour. This also stops a stale `Confirmed`/`Active` booking whose window has already passed from hiding a lot forever (there is no sweeper).
- The subtraction now runs through one SQL shape (`FacilityAvailability.LoadOccupiedIntervalsAsync`) and returns `OccupiedInterval`s, with the pure `CountOverlapping` on top, so any slot can be counted without touching the database.
- **New `GET /facilities/{facilityId}/availability?vehicleType=&date=`** — the "Book a spot" grid: the **hourly** slots of a Kathmandu day (`1–2 PM`, `2–3 PM`, …), today starting at the next local hour so an hour that has already begun is never offered. Each slot carries `capacity`, `available` and `isBooked`: green when `available > 0`, red only when the lot is **full** — not merely "someone has one". A rider may instead ask for one exact window with `fromUtc`/`toUtc`, which is how a **multi-slot** selection gets re-checked: individually-green hours can still leave the combined window full (capacity 2 with one booking 2–3 PM and another 3–4 PM ⇒ each hour green, 2–4 PM red).
- **New `GET /bookings/init?facilityId=`** — the booking screen's static data: the parking's name, its per-type occupancy, and the rider's own vehicles **filtered to the types this lot serves**. The rider picks one and its `vehicleId` goes to `POST /bookings`, so the **server** resolves the vehicle type and applies the Parkwo rate (already the rule — the client never sends a price or type). A car-only lot drops out of a bike rider's picker here, and the pin feed (`vehicleType`) already kept it off the map, so no screen is ever handed a category it would have to grey out — no 409 and no "Rs 0/hr" to explain away. (Availability is not in this response: it depends on the picked type and day, and lives in the grid below.)
- **New `GET /facilities/{facilityId}/detail`** — the rider's "View details" screen. The pin popup is deliberately thin (name, address, rating, per-type availability + rate), so this adds the **description and the whole image gallery**, plus a per-type block of `occupancy` / `available` (the pin's `[now, now+1h)` window, so screen and map agree) / `pricePerHourNpr`. **Verified-only** — a lot still being set up is 404, as if it never existed. Reviews come from the existing `GET /facilities/{facilityId}/reviews`. The response is never owner-shaped: no pending capacity, land area or rejection reason, because it reuses neither the owner read nor its DTO. An optional `vehicleType` repeats the pin's rule and 404s a lot that serves no space of that type, so a car rider cannot open a bike-only lot even by URL.
- Slot boundaries are **local** hours. Nepal is UTC+5:45, so a UTC-hour boundary would render as `1:15–2:15 PM`; `LocalTime` gained `StartOfLocalDayUtc` / `EndOfLocalDayUtc` / `CeilToLocalHour` / `FormatTime` / `LocalDateOf` for this. Matching rules live in the pure, unit-tested `AvailabilitySlots` / `AvailabilityWindow`.
- The grid is **advisory**: the SERIALIZABLE gate in `POST /bookings` is still the authority, and a 409 should send the app back for a fresh grid.
- Build + tests pass (338, +40).

### 2026-10-19 — Nearby search: fixed 1 km "near me" + name/address search in the same endpoint

- `GET /facilities/nearby` gained an optional `query` and **lost `radiusKm`**. A blank `query` is the old "parkings near me": Verified lots within a fixed radius that now lives in configuration (`Nearby: NearMeRadiusKm`, default **1**, env `Nearby__NearMeRadiusKm`) — small on purpose, since nobody walks kilometres to park, and the radius is no longer something a client can widen.
- With `query`, the same endpoint searches **name and address** (Verified paid facilities plus active, non-deleted free parkings) and applies **no distance filter**, so a rider in Boudha can find a lot in Durbarmarg. `latitude`/`longitude` are still required and are used only to compute each hit's `distanceMeters` and to break ordering ties.
- Matching is blunt and cheap on both sides: the term and the stored columns are lowercased with **every space removed**, so `Durbarmarg`, `Durbar Marg` and `durbar marg` are one search. EF renders `Contains` as a `LIKE` pattern and escapes the term itself, so a rider typing `%` or `_` matches those characters rather than everything. Query length is **2–50** (400 outside); a blank/whitespace `query` means "near me".
- Ordering puts match quality first — name **prefix** (0), name **contains** (1), address-only (2) — then nearest, max **50** overall. `vehicleType` filtering, the "available spaces" drop-to-zero rule and the availability subtraction are unchanged and apply in both modes, so search can never advertise a space the booking gate would refuse (409).
- The matching rules live in one pure, unit-tested helper (`FacilityTextSearch`: `Normalize` / `HasQuery` / `Rank`). There is deliberately **no Nepali/Devanagari transliteration**, and **no geocoding or place search in the backend** — the app layers its own place search in front and uses this endpoint for Parkwo's own pins.
- Build + tests pass (298, +30).

### 2026-10-12 — Gate staff as a first-class identity (staff app login, BackOffice CRUD, staff-only scans)

- New `Staff` entity + table (migration `20261011190019_AddStaff`): Name, canonical PhoneNumber, unique Email (the login), `PasswordHash`, `MustChangePassword`, `DateOfBirth` (not an age), `Gender`, `DeviceName`/`DeviceBrand` (tracking metadata only — no device binding), one `FacilityId`, `IsActive`, `IsDeleted` (soft delete), `LastLoginAtUtc`. Staff are **not** app users: separate table, separate credentials, no rider account, vehicle or bookings. A staff member is tied to exactly one facility. `StaffRefreshToken` is a separate table from the rider `RefreshToken` (whose FK points at `User`) so a staff session can never borrow the wrong identity.
- Staff auth (own `IStaffTokenService`, role claim `Staff`): `POST /staff/auth/login` (email + password → access token + rotating refresh token + `mustChangePassword`), `POST /staff/auth/refresh-token`, `POST /staff/auth/logout`, `POST /staff/auth/change-password`, and `GET /staff/profile`. A password is required once per day because the refresh token is the only server session and staff sessions use a short lifetime (`Jwt:StaffRefreshTokenExpirationDays`, default **1**) — **PIN/fingerprint are a local device convenience that unlock the stored token and never reach the server** (there is deliberately no PIN endpoint).
- Account lifecycle: BackOffice `POST /backoffice/staff` generates a random password (`PasswordGenerator`, one of each character class) and **emails it** (`IEmailSender` — Resend's HTTP API on Render, SMTP elsewhere, console fallback when unconfigured; see Hat 5) with `MustChangePassword = true`. The account is created whether or not the mail goes out; a failed send is recovered with **Resend Invite**, not by recreating the staff member. Operational routes (gate + walk-in desk) are gated by policy `StaffOperational`, which reads the live staff row and refuses until the generated password has been changed; login/refresh/change-password/profile stay reachable. `PUT /backoffice/staff/{id}/password` resets + re-emails + re-forces the change. The email must be a valid address, and it **is** the username.
- BackOffice staff CRUD (`BackOfficeOnly`): `GET /backoffice/staff?facilityId=&search=&status=` where `status` is **all | active | inactive** (absent = all; any other value is a 400 — the three states are handled, not hardcoded), plus `GET /backoffice/staff/{id}`, `GET /backoffice/staff/init` (facility id/name dropdown + genders + status options), `PUT /backoffice/staff/{id}`, `PUT /backoffice/staff/{id}/active`, `PUT /backoffice/staff/{id}/password` (reset), `PUT /backoffice/staff/{id}/resend-invite` (re-issues the first password; 409 once the staff member has set their own), `DELETE /backoffice/staff/{id}` (soft delete). Rows carry `mustChangePassword`, which is what the Resend Invite button keys off. Email uniqueness is enforced across all rows, including soft-deleted ones — the login is unique for good.
- **Scan rights are staff-only.** `GateAccess.CanScanAsync` no longer authorises a provider owner or an org Monitor/Admin/Owner; it requires a live (active, non-deleted) staff member assigned to the facility. `POST /gate/entry-exit` and every `walkins/*` route moved from `ProfileComplete` to `StaffOperational`, and all walk-in/gate handlers read `ICurrentUserService.StaffId`.
- **Every gate action now records the staff member** — for both online bookings and walk-ins. `Booking.OpenedByStaffId` (walk-in desk), `Booking.EnteredByStaffId`/`ExitedByStaffId` (scans) and `Payment`/`OverstayPayment`.`VerifiedManuallyByStaffId` (manual settlement) replace the old provider/org attribution. The legacy `EnteredByUserId`/`ExitedByUserId`/`VerifiedManuallyByUserId` columns are kept so historic rows stay readable but are **no longer written**; provider scan attribution is retired.
- Build + tests pass (268, +9).

### 2026-10-11 — Walk-in desk (staff-opened bookings for riders with no account)

- Bookings can now exist **without a rider account**: `Booking.UserId` and `Booking.VehicleId` became nullable, `Booking.IsWalkInBooking` marks such a row, and the rider's details travel as unverified **snapshots** (`WalkInRiderName`, `WalkInPhoneNumber`, `WalkInPlateNumber`). No synthetic guest `User`/`Vehicle` is ever created — a volunteered name or phone cannot collide with, squat on, or pollute a real account. For the same reason `Payment.UserId` and `OverstayPayment.UserId` became nullable, and both gained `VerifiedManuallyByUserId`/`VerifiedManuallyAtUtc`. Migrations `20261011174105_AddWalkInBooking` (two `DROP NOT NULL` + snapshot columns) and `20261011174823_AddWalkInOverstayPayments`.
- Gate staff (provider owner, or a Monitor/Admin/Owner in the owning org — the existing `GateAccess` trust boundary) drive the whole flow: **create → pay → verify → issue the one shared pass → scan in / resolve by phone and scan out**. Every route is facility-scoped and re-authorises the caller against that facility, so a walk-in opened at one lot cannot be paid, passed or closed at another. Riders can no longer reach the desk: the handlers all check gate access and return 403.
- `POST /walkins` opens a `PendingPayment` hold (10 min) through the **same SERIALIZABLE availability gate** as `POST /bookings`, so a walk-in and an app booking can never double-sell the last space; an early exit / lapsed hold releases the space the same way. Required fields are vehicle type, hours, rider name, phone **and plate** — the phone is the exit-fallback lookup key, and the plate is what staff match the physical vehicle against when a QR will not scan. Price is the Parkwo rate, snapshotted; a walk-in over 24 h is rejected as a mistyped digit.
- `POST /walkins/{id}/pay` starts the prepaid charge and returns the gateway pay-URL; the staff device renders it as a **dynamic QR** the rider scans with any phone. `POST /walkins/{id}/verify-payment` is the "rider paid, webhook is slow" override — it settles the latest attempt on the staff member's visual confirmation, records who confirmed it, and confirms the booking; a later real callback reconciles as a no-op and can never double-charge (the existing `ProcessPaymentCallbackCommand` still settles the normal webhook-first case).
- `GET /walkins/{id}/pass` issues the **same signed pass an app rider gets** (same `ParkingPassService`, same nonce) to the staff device, which shows it to the rider to photograph. Entry and exit then run through the existing single-gate `POST /gate/entry-exit` — direction from state, no parallel scan logic. The scan response now falls back to the walk-in plate when there is no linked vehicle.
- Exit fallback for an unreadable QR: `GET /walkins/lookup?facilityId=&phone=` searches **today's** walk-ins at that facility under the normalised number (a Kathmandu day, so a shift across local midnight stays findable) and returns the **full snapshot captured at creation** — vehicle type, purchased hours, rider name, phone, plate and amount — so staff can match the plate and proceed. It returns every match rather than one (a picker, not a silent guess), and `POST /walkins/{id}/exit` closes the chosen stay through the identical `Complete()` + overstay-snapshot path the scan uses — so the overstay the rider is offered is one frozen number either way, and a stay can be checked out without any QR at all.
- Overstay settlement for a walk-in (a rider with no app cannot call the account-owned `POST /payments/overstay`): `POST /walkins/{id}/overstay-pay` restarts the post-exit charge on the staff device as a dynamic QR, and `POST /walkins/{id}/verify-overstay` is its manual override. `GET /walkins?facilityId=&status=` is the staff board (e.g. `status=1` = unpaid holds to chase, `status=3` = still parked).
- Rider reads that key on the owner (booking detail / pass / transactions / overstay summary) reject a walk-in's null owner with 403, exactly as intended — a walk-in can neither block a rider's new booking nor be blocked by one.
- Build + tests pass (259, +28).

### 2026-10-11 — Parkwo-listed public free parkings (display-only map markers)

- New `FreeParkingFacility` (+ `FreeParkingFacilityImage`) entity, table, EF config and migration `20261011152858_AddFreeParkingFacility`. It is deliberately a **separate table**, not a nullable-provider `ParkingFacility`: free parkings have no provider, no approval and no price, and must never be bookable — a separate table guarantees the booking gate and the review flow (both keyed on `ApprovalStatus == Verified`) can never pick one up.
- Fields: name, description, address, required lat/long (from which a GiST-indexed PostGIS `Location` point is derived), nullable two/four-wheeler occupancy (informational — never gated), `isActive` (publish toggle), `isDeleted` (soft delete) and optional images. No `providerId`, no prices, no approval, no ratings.
- BackOffice CRUD (BackOffice token): `POST /backoffice/free-parkings` and `PUT /backoffice/free-parkings/{id}` are each **one multipart request** carrying the fields *and* the photos (mirrors `POST /licenses`), plus `GET /backoffice/free-parkings?name=&isActive=` (one endpoint returning **all** non-deleted rows ordered by name; optional case-insensitive `name` partial search and `isActive=true/false` for Active/Inactive), `GET /backoffice/free-parkings/{id}` (detail, with images, for populating the edit page) and `DELETE /backoffice/free-parkings/{id}` (soft delete, also flips `isActive` off). On update the request's image set is the final state: `keepImageIds` retains existing photos, `files` appends new ones, and anything not kept is deleted. Images are stored under `free-parking-images/` in S3; the operator's id is recorded in `createdBy`/`updatedBy`.
- **Soft-deleted rows are never surfaced anywhere** — not to riders and not in BackOffice list or detail. A row that is absent either does not exist or is deleted, and is recoverable only by a manual data patch. Detail shows active *and* inactive rows (and 404s a deleted one).
- `GET /facilities/nearby` now merges active, non-deleted free parkings into the same nearest-first list with `isFree = true` and price `0`; provider-owned paid facilities carry `isFree = false`. In `vehicleType` mode a free lot is kept unless it explicitly declares `0` of that type (null = unknown → kept). Still max 50 overall.
- New rider read `GET /free-parkings/{id}` (auth) backs the "tap a marker → detail" screen — only active, non-deleted rows, with images resolved to reachable URLs. There is no booking path: free parkings never touch `POST /bookings`.
- Build + tests pass (231, +4).

### 2026-10-11 — Availability feeds now subtract live bookings

- `GET /facilities/nearby` no longer reports `available == occupancy`. Every space already spoken for is subtracted: a paid booking whether the stay is in progress or still scheduled, plus an unexpired checkout hold (`PendingPayment`) — deliberately the same set `CreateBookingCommand` counts, so the feed can never advertise a space the booking gate would refuse (409). Early exits (`SpaceReleasedAtUtc`) and lapsed holds release the space lazily.
- Owner-facing reads gained the same real availability: `GET /facilities` (list) and `GET /facilities/{id}` now carry `twoWheelerAvailable` / `fourWheelerAvailable` next to their occupancy, so an owner sees "7 / 12" (7 free of 12) on their dashboard.
- The `vehicleType` mode of `GET /facilities/nearby` ("available spaces near me") now drops facilities whose remaining count of that type has hit zero, instead of only filtering on `occupancy > 0`. Plain "parkings near me" (no `vehicleType`) still lists all lots as map pins.
- The rule lives in one shared helper, `FacilityAvailability.LoadTakenSpacesAsync` / `Available`, so every feed reports the same number; `BookingAvailability` stays the pure, unit-tested math underneath.
- No migration (read-only query). Build + tests pass (227).

### 2026-10-08 — Provider rates removed; Parkwo sets the price

- Facilities no longer carry per-type prices — `TwoWheelerPricePerHourNpr` / `FourWheelerPricePerHourNpr` columns, request fields and responses are gone (migration `20261008044802_RemoveProviderFacilityRates` drops both columns; existing bookings keep their snapshotted rate). Providers declare occupancy and area only at `POST /facilities`.
- The marketplace rate is central, config-driven, and set by Parkwo: new `ParkwoPricing` section (`TwoWheelerPricePerHourNpr` default 40, `FourWheelerPricePerHourNpr` default 100) with `ParkwoPricing__*` env passthrough in compose + `.env.example` for promos/pricing experiments.
- `POST /bookings` snapshots the configured rate onto the booking at create (same rule as before: the booking's own `PricePerHourNpr` drives the total and any overstay) — past bookings are never re-priced. `GET /facilities/nearby` still shows a per-type price, now the Parkwo rate rather than a facility-supplied one.

### 2026-10-06 — Single-gate scans, overstay settlement, config comments, rebuilt Figma flow

- **Single-gate scan endpoint.** `POST /gate/entry-exit` replaces `POST /gate/entry` + `POST /gate/exit`: the same QR is presented at one gate helmed by one phone — the booking's own state picks the direction via `GateRules.DirectionFor(Status)` (Confirmed/Active → Entry, Completed → Exit), so there is no entry/exit button a tired attendant can press wrong. New `ScanGateCommand`/`ScanGateResponse` under `Bookings/Commands/ScanGate`; the `ScanEntry/` + `ScanExit/` command folders are deleted and DI re-registered. The handler stays **SERIALIZABLE** — two taps must not both admit on the way in, nor both close and record an overstay on the way out.
- **Overstay settlement (kept out of the booking state machine).** New `OverstayPayment` entity + table (migration `20261006090604_AddOverstaySettlement`). Overstay pricing/grace (`OverstayPricing`, `LocalTime` helpers, config-driven) never touches the booking — the booking is already `Completed` and the space freed at the exit scan; the overstay is a separate debt. `POST /payments/overstay` (`CreateOverstayPaymentCommand`) starts the charge and its own callback `GET /payments/khalti/overstay/return` (AllowAnonymous, `ProcessOverstayPaymentCallbackCommand`) reconciles via `OverstayPaymentStatus.LoadAsync`/`UpdateRow`. New rider interrogations: `GET /bookings/{id}/exit-summary`, `GET /bookings/{id}/overstay/summary`, `GET /bookings/{id}/transactions` (merges prepaid + overstay payments). Amounts are snapshotted at the scan and flow as paise + pre-formatted local times.
- **Config use-site comments.** Values sourced from configuration are annotated at every usage site (Khalti/gateway config, JWT + back-office token services, pass settings, pricing, the summary endpoints) so callers always read the same source and never re-derive a constant.
- **Figma flow rebuilt as a single journey.** `design/figma` now hosts one booking→payment→gate plugin (book → pay → QR → staff entry scan → park → exit scan with the two-button "QR scanned"/"Continue" confirm → case closed or overstay branch), sized to the 3-page Figma Starter quota. The old 6-journey version is preserved in `design/_backup/old-full-flow/`. Import `design/figma/manifest.json` into Figma (Plugins → Development) and run "Parkwo Flow Designer".
- Build + tests pass (221/221).

### 2026-09-28 — Config env parity + license pipeline cleanup

- `ParkingStandards__*` env keys added to `docker-compose.yml` (test server now carries both `Upload__*` and `ParkingStandards__*`; on Render/AWS set the same keys as plain env — only secrets belong in a vault).
- License submission pipeline moved out of the API tier: `POST /licenses` only maps the multipart form to `CreateDrivingLicenseCommand` (raw strings + file records); parsing, `UploadValidation`, S3 upload, duplicate checks and persistence all run in the handler. Shared helpers (`UploadValidation`, `LicenseCategoryParser`, `ApprovalTransitions`, `ParkingCapacity`) live in `Application/Common/Helpers`.
- No migration (no schema change). Build + tests pass.

### 2026-09-28 — Capacity counts replace spot rows (approval-gated increases)

- Deleted `ParkingSpot` entirely (entity, table, `POST /facilities/{id}/spots`, config, responses). Lots are no longer bay rows — a facility declares `twoWheelerOccupancy` + `fourWheelerOccupancy` (each ≥ 0, sum ≥ 1), nullable `landAreaSqM`, and per-type hourly prices (`twoWheelerPricePerHourNpr`, `fourWheelerPricePerHourNpr` > 0, replacing per-spot pricing for future billing). Migration `ReplaceSpotsWithOccupancy` drops `ParkingSpots` (existing bay data is dev-only).
- Capacity increases are approval-gated: `PUT /facilities/{id}/capacity` (owner, partial allowed) writes straight through for non-Verified lots, but stages merged totals into `pending*` columns for `Verified` lots — the app keeps serving current numbers. `PUT /backoffice/facilities/{id}/capacity-approval { approve, rejectionReason? }` flips pending live (reason required on reject, shown to owner). The lot stays `Verified` throughout.
- Compliance assist: `ParkingStandards` config (`twoWheelerAreaSqM: 2`, `fourWheelerAreaSqM: 12.5`, overridable via `ParkingStandards__*` env); BackOffice detail computes `estimatedAreaRequiredSqM` + `exceedsLandArea` from claimed occupancy vs declared area (advisory — layout varies). `ParkingCapacity` helper covered by 8 xUnit tests.
- Nearby/booking implications: `GET /facilities/nearby` filters `occupancy > 0` of the requested type and returns `available/occupancy/price` per type (`available == occupancy` until bookings subtract holds). Rider-facing copy becomes "7/12" per type. Seat-map stays a future `HasMarkedParkingLot` upgrade.
- Owner visibility: my list/detail carry `hasPendingCapacityChange` + the pending set. Build + tests pass (49/49).

### 2026-09-28 — Single approval per trust question (provider approval removed)

- `ParkingProvider` is no longer approvable: dropped `ApprovalStatus` + `RejectionReason` columns (migration `RemoveParkingProviderApproval`), deleted `PUT /backoffice/parking-providers/{id}/approval` + its command/validator, and removed the `?approvalStatus=` filter from `GET /backoffice/parking-providers` (now an unfiltered oversight list). Provider responses (mobile + BackOffice) no longer carry status fields.
- Rationale: the provider row carries no reviewable evidence — compliance reviews the combined lot (facility + owner info + photos + prices) on the facility detail screen. One operator can run many facilities; each lot is approved on its own evidence. Approvable entities are now exactly three: **Organization** (PAN body), **Facility** (lot quality), **DrivingLicense** (rider permit, verified for record — soft, no hard booking gate).
- Mobile effect: creating a provider returns immediately with no pending state; `GET /facilities` lists **all** facilities across the caller's providers with per-lot status. No migration backfill (columns dropped pre-launch). Build + tests pass.

### 2026-09-28 — BackOffice API split per area

- Deleted the `BackOfficeApi` monolith; now one group per area under `ParkingApp/Apis/BackOffice/` sharing a `BackOfficeGroup` base (`BackOfficeOnly` policy + init-code parsers): `Auth/BackOfficeAuthApi.cs` (`auth/login`, `init`; future `auth/logout`, `auth/change-password`), `Riders/`, `Organizations/`, `Providers/` (list only, no approval), `Facilities/`, `Licenses/` (each with its list/detail + `{id}/approval` PUT). Routes unchanged — auto-discovered via `MapEndpoints()`.
- No migration (no schema change). Build + tests pass.

### 2026-09-28 — BackOffice approve/decline flow (supply unblocked)

- New `PUT /backoffice/organizations/{id}/approval`, `PUT /backoffice/facilities/{id}/approval`, `PUT /backoffice/licenses/{id}/approval` (BackOffice-only; body `{ approvalStatus, rejectionReason? }`, route id wins via `request with`) → `Unit` (re-fetch the list). Until now the BackOffice was read-only, so nothing could ever leave `Pending` — nearby search would have returned zero lots. (Provider approval was cut same-day — see "Single approval" entry; approvable = org, facility, license.)
- Shared transition matrix (`ApprovalTransitions.IsAllowed`, 16 xUnit tests): `Pending → Verified|UnderReview|Rejected`; `UnderReview → Verified|Rejected`; `Rejected → UnderReview`; `Verified → UnderReview` (re-audit only); same-status and all other moves rejected with an explicit message.
- New nullable `RejectionReason` (max 500) on the approvable entities — required when rejecting (validator), cleared on verify, cleared on license resubmit. Surfaced in every related response (my orgs/facilities/license + all BackOffice lists/details) so owners see *why*.
- New `GET /backoffice/licenses?approvalStatus=` queue (license id, rider contact, number, categories, photo URLs, expiry) — licenses previously had no compliance surface at all.
- Migration `AddApprovalRejectionReason` (4 nullable columns, no backfill needed). Build + tests pass.

### 2026-09-28 — Nearby search + HasMarkedParkingLot flag

- New `ParkingFacility.HasMarkedParkingLot` (`bool`, default `false`) — set at `POST /facilities` via the UI toggle; surfaced in all facility responses (my list/detail, BackOffice list/detail). Later decides seat-map vs slot-count UI per facility.
- New `ParkingFacility.Location` (PostGIS `geography(Point, 4326)`, GiST-indexed, derived from lat/long at create) — `Latitude`/`Longitude` doubles stay the API contract; `Location` is query-only. Backfilled for existing rows in-migration.
- New `GET /facilities/nearby?latitude=&longitude=&radiusKm=&vehicleType=` (auth, nearest-first, max 50) with two modes: no `vehicleType` = **"parkings near me"** (pure spatial, `Verified` + has coords + within radius); with `vehicleType` (code `1`/`2`) = **"available spaces near me"** (adds `occupancy > 0` filter for that type). `radiusKm` default 5, max 20 (400 beyond); lat/lng range-validated.
- Response per lot: `distanceMeters`, rating, `imageCount` + `firstImageUrl`, `hasMarkedParkingLot`, and per type `available`/`occupancy`/`pricePerHourNpr` (`available` = occupancy minus every live booking — in progress or scheduled — and unexpired holds; early exits/lapsed holds release lazily).
- `NetTopologySuite` referenced by Domain (geometry only) + Application; `UseNetTopologySuite` was already wired in DI.
- Migration `20260928151516_AddFacilityMarkedFlagAndLocation` (flag + geography column + backfill + GiST). Build + tests pass.

### 2026-09-28 — Upload limits moved to config (extensions jpg/jpeg/png)

- Deleted the `AllowedImageTypes` / `MaxImageBytes` constants duplicated in `ProfileApi`, `FacilityApi`, `LicenseApi`. New `UploadSettings` section (`MaxImageSizeInMB: 5`, `AllowedImageTypes: [jpg, jpeg, png]`) in `appsettings.Development.json` + `Upload__*` env passthrough in compose — override on the server later via `Upload__MaxImageSizeInMB` / `Upload__AllowedImageTypes__0..n` env vars, no code change. Code defaults match when the section is absent (no startup throw, unlike Jwt/Storage).
- Validation is now extension-based (`Path.GetExtension`, case-insensitive) + size check in one shared helper (`UploadValidation.ValidateImage`); MIME-type sniffing dropped. Note the type allowlist narrowed: **webp/gif no longer accepted** (was jpeg/png/webp/gif).
- No migration (no schema change). Build + tests pass.

### 2026-09-28 — Driving licenses + vehicle details (brand/model/color/category)

- New `VehicleCategoryEnum` (`Scooter = 1`, `Motorcycle = 2`, `CarJeepVan = 3`) — what the vehicle **is**. `VehicleTypeEnum` (`TwoWheeler`/`FourWheeler`) stays as the **spot-size** class; the two must agree (`Scooter`/`Motorcycle` ↔ `TwoWheeler`, `CarJeepVan` ↔ `FourWheeler`, enforced by `LicenseCoverage.MatchesSpotType` in the vehicle validator).
- New `LicenseCategoryEnum` (Nepal DoTM letters on the card: `K = 1` scooter/moped, `A = 2` motorcycle, `A1 = 3` heavy motorcycle, `B = 4` car/jeep/van) with a server-side coverage matrix (`LicenseCoverage.Covers`): Scooter ← K/A/A1, Motorcycle ← A/A1 (K rejected), Car/Jeep/Van ← B only. No cross two↔four coverage. 17 xUnit tests lock the matrix.
- New `DrivingLicense` entity (one row per user: `LicenseNumber` globally unique, `Categories` as Postgres `integer[]`, front/back photo URLs in S3 `license-images/`, `ExpiryDate`, `ApprovalStatus` default `Pending`) + table `DrivingLicenses` (unique `UserId`, unique `LicenseNumber`, cascade delete).
- New endpoints (auth): `POST /licenses` (multipart: `licenseNumber`, `categories` comma-separated codes e.g. `"2,4"`, `expiryDate` `yyyy-MM-dd`, files `front`+`back` jpg/jpeg/png ≤ 5 MB (limits from `Upload` config — see Change Log 2026-09-28) — creates `Pending`; resubmission allowed only after `Rejected`, old photos deleted best-effort) → `Guid`; `GET /licenses` → license with category descriptions + approval status (404 when nothing submitted); `GET /licenses/init` → `{ licenseCategories[] }`. `GET /vehicles/init` now also returns `{ vehicleCategories[] }`.
- `Vehicle` gains `VehicleCategory`, `Brand`, `Model`, `Color` (all mandatory at `POST /vehicles`, surfaced in `GET /vehicles` with descriptions — for lost-bike identification). `POST /vehicles` additionally checks a **Verified** license: insufficient categories → 409 (no license / non-Verified license → allowed; the hard gate moves to bookings). The booking-time license gate + BackOffice license verification queue are next.
- Migration `20260928134240_AddDrivingLicenseAndVehicleDetails`. Build + tests pass.

### 2026-09-22 — Enum-as-request, dropdown init APIs, slim write responses

- `CreateVehicleCommand.VehicleType` changed from `string` to `VehicleTypeEnum` — the manual `Enum.TryParse` in the handler is gone; the validator moved from `IsEnumName` (string-only) to `IsInEnum()`, matching the existing `UpdateProfileCommand.Gender` precedent.
- `Program.cs` now registers `JsonStringEnumConverter` via `ConfigureHttpJsonOptions`, so enum names (`"TwoWheeler"`, `"Male"`, case-insensitive) bind from JSON bodies — plain ints (`1`, `2`) still bind, and numeric strings (`"1"`) bind too. This also fixes `PUT /profile` `"gender": "Male"`, which had the same latent issue.
- New common dropdown model `ListModel<T>` (`ParkingApp.Application/Common/Models/ListModel.cs`, `Code` = enum int value as string, `Text` = `[Description]` via `ToDescription()`) with `ListModel<T>.FromEnum()` factory.
- New auth-required init endpoints for dropdowns: `GET /profile/init` → `{ genders[] }`, `GET /vehicles/init` → `{ vehicleTypes[] }`, e.g. `{ "code": "1", "text": "Two wheeler" }`. Mobile shows `text`, posts back `code`.
- Write responses slimmed to ids — creates/updates no longer echo the request: `CreateVehicle` / `UpdateProfile` / `CreateOrganization` / `CreateParkingProvider` / `CreateParkingFacility` / `CreateParkingFacilityReview` → `Guid`; batch `CreateParkingSpots` → `Unit` (new `Application/Common/Unit.cs`; the client already has the `facilityId` from the URL). The 7 echo response DTOs were deleted and a dead re-query for spot counts (only used to build the echo) was removed from the spots handler. Mobile re-fetches display data via the existing `GET`s. Auth/OTP/login payloads untouched.
- Documented contracts: `DateOfBirth` is `DateOnly` — mobile sends `"yyyy-MM-dd"` (e.g. `"1998-06-15"`; no time component, other formats 400); `Vehicle.Name` is a free-text display label (`"Daily Dio"`) so riders can tell multiple plates apart — `VehicleType` drives spot matching, `VehicleNumber` is identity.
- No migration (no schema change). Build passes.

### 2026-09-19 — Onboarding: phone from request, gender/DOB mandatory

- `PUT /profile` takes `FullName`, `PhoneNumber`, `Email`, `Gender`, `DateOfBirth`. The target row is found by the request phone (the OTP-time "dirty" row; UI shows it locked) — a changed/unknown number returns 404 — and must belong to the token owner (403 otherwise, blocking cross-account overwrites). Gender/DOB mandatory; `IsProfileComplete` = name + email + gender + DOB (picture stays optional).
- No migration (no schema change). Build passes.

### 2026-09-19 — Facility images (S3) + ratings & reviews + profile picture

- **Images are optional at onboarding, S3-backed.** One `parkingapp` bucket, three prefixes: `facility-images/`, `profile-images/` and `free-parking-images/` (S3 "folders" are key prefixes). `POST /facilities/{id}/images` (multipart, owner-only) and `POST /profile/picture` (single file, replaces the previous one — the old object is deleted best-effort) are the standalone uploads; free-parking photos instead ride along with the create/update multipart requests. Only the public URL is persisted (`ParkingFacilityImages` / `FreeParkingFacilityImages` rows / `Users.ProfileImageUrl`); jpg/jpeg/png ≤ 5 MB (limits from `Upload` config — override via `Upload__*` env vars).
- **Compliance sees the evidence.** Facility list/detail responses (mobile + BackOffice) carry `ImageCount` and the image list — facilities with no images are the ones compliance spends manual review time on.
- **Rating stored on the table, reviews in their own table** (the standard Booking/Google pattern): `ParkingFacilities` gains `AverageRating` + `RatingCount`, recomputed transactionally on each accepted review; `ParkingFacilityReviews` holds one row per review (`FacilityId`, `AuthorId`, `Rating` 1–5, optional `Comment`), with a **unique `(FacilityId, AuthorId)`** constraint = one review per rider per facility.
- **Usage proof deferred to bookings (no visit table).** A dedicated `ParkingFacilityVisits` entity was considered and removed — an owner-recorded visit is gameable and becomes dead code once bookings arrive. Reviews currently require a `Verified` facility + the one-review rule; a `TODO(bookings)` in the handler marks where a completed-booking/payment check slots in.
- Migration `20260919113358_AddFacilityImagesReviewsAndProfilePicture` (images + reviews tables, rating columns, `Users.ProfileImageUrl`). Build + tests pass.

> If your local DB already applied the superseded `20260919112536_AddFacilityImagesReviewsAndVisits` migration, downgrade first: `dotnet ef database update AddParkingFacilityAndSpot --project ParkingApp.Infrastructure --startup-project ParkingApp`, then update normally (or drop the dev DB and re-apply all).

### 2026-09-19 — Parking facilities + parking spots (supply catalog)

Providers can now list their parking inventory immediately after their `ParkingProvider` profile exists — no approval gate. The compliance team reviews each facility (name, address, spot counts by vehicle type) through BackOffice before approving it.

- **New entities**: `ParkingFacility` (belongs to a `ParkingProvider`, `ApprovalStatus` Pending by default) and `ParkingSpot` (per spot: `SpotNumber`, `VehicleType` two/four-wheeler, `PricePerHourNpr`, `IsActive`). New tables `ParkingFacilities`, `ParkingSpots` (migration `20260919103951_AddParkingFacilityAndSpot`).
- `POST /facilities` (auth) — `CreateParkingFacilityCommand`; caller must **own the provider** (individual profile or an `Owner` member of the owning company). Facility starts `Pending`.
- `GET /facilities` (auth) — `GetParkingFacilitiesQuery`; facilities under my providers, each with `TwoWheelerCount` / `FourWheelerCount` + approval status.
- `GET /facilities/{id}` (auth) — `GetParkingFacilityByIdQuery`; full facility with its spots.
- `POST /facilities/{id}/spots` (auth) — `CreateParkingSpotsCommand`; **batch-add** spots with spot number, vehicle type and per-hour price. Spot numbers are unique per facility (request + DB conflict → 409).
- `GET /backoffice/facilities?approvalStatus=` and `GET /backoffice/facilities/{id}` — compliance review: lists with owner contact + spot counts; detail shows every spot and its pricing.
- `ProviderOwnership` helper centralizes the "owns this provider" check (individual `OwnerUserId` OR `Owner` role on the owning org).
- Build + tests pass. No booking/availability yet — that's the next phase.

### 2026-09-19 — Mobile endpoints for organizations + parking providers

Now a rider can create a **business (organization)** and register as a **parking provider** from the app — before this, only the BackOffice could *read* them.

- `POST /organizations` (auth) — `CreateOrganizationCommand`; caller becomes the **Owner** member (`UserOrganization` row with `Owner` role) and The organization is created with `ApprovalStatus = Pending` (BackOffice must verify before it can trade). Registration number is unique-checked (409 on conflict).
- `GET /organizations` (auth) — `GetOrganizationsQuery`; organizations the caller belongs to, each with the caller's `Role` + `RoleDescription`.
- `POST /parking-providers` (auth) — `CreateParkingProviderCommand`; two flavors driven by `ProviderType`:
  - **Individual** → profile attached to the caller (`OwnerUserId`), one per account (409 if the user already has one).
  - **Company** → `OrganizationId` required, and the caller must **own** that organization (`Owner` role, else 403); one provider per organization (409 if registered).
  - Provider starts `ApprovalStatus = Pending`.
- `GET /parking-providers` (auth) — `GetParkingProvidersQuery`; the caller's individual profile plus the profiles of organizations they belong to.
- Every response carries the enum value **and** its `[Description]` (`ApprovalStatusDescription`, `ProviderTypeDescription`, `RoleDescription`), consistent with the profile/vehicles convention.
- No schema change — no new migration. Build + tests pass.

### 2026-09-19 — BackOffice: approval workflow + admin console API

Introduced the **BackOffice** (Parkwo admin/compliance) side: organizations and parking providers must be **approved** before they can do business; riders do not (no KYC needed).

- `VerificationStatusEnum` renamed to **`ApprovalStatusEnum`** (`Pending = 1`, `Verified = 2`, `UnderReview = 3`, `Rejected = 4`) — it now applies to both `ParkingProvider` (column renamed `VerificationStatus` -> `ApprovalStatus`) and the new `Organization.ApprovalStatus`. Enums stay description-carrying; both are `Pending` by default (DB default).
- New `BackOfficeUser` entity (`UserName`, `FullName`, `Email`, `PasswordHash`, `IsActive`, `LastLoginAtUtc`) + table `BackOfficeUsers`, wired into `ApplicationDbContext` / `IApplicationDbContext`.
- **`POST /backoffice/auth/login`** (anonymous): password-based (no OTP) → issues a JWT with `Role = BackOffice` claim. Passwords are PBKDF2-hashed (`PasswordHasher`, SHA256, 100k iterations) — plain text is never stored.
- New CQRS queries: `GetRidersQuery` (optional `?vehicleType=`), `GetOrganizationsQuery`, `GetParkingProvidersQuery` (optional `?approvalStatus=`).
- New `BackOfficeApi` endpoint group: list riders / organizations / parking providers. All list endpoints require the **`BackOfficeOnly`** authorization policy (`Role = BackOffice`).
- **Seeded SuperAdmin** via migration (`BackOfficeUsers` seed): `SuperAdmin` / `superadmin@gmail.com` / `P@ssw0rd` (stored as a precomputed PBKDF2 hash, never plain).
- Migration `20260919100539_AddBackOfficeApprovalAndSeed` created. Build + tests pass.

### 2026-09-19 — Phone-first OTP auth (Pathao/InDrive-style) + vehicles

Replaced collect-everything-upfront registration/login with a phone-number-first, OTP-driven flow.

- `POST /auth/send-otp` replaces `/auth/register` + `/auth/login` — the client sends only `phoneNumber` (+ optional `channel`). **Purpose is derived server-side**: `Login` if the number exists, `Registration` if not — the client never sends or sees it, so no account-status leaks. Purpose/status/channel stay maintained on every OTP record.
- `POST /auth/verify-otp` sends no purpose either. It validates the latest pending OTP, then resolves the account **by number match**: unknown number → auto-create a phone-only account + login; known number → login. Response flags `isNewUser` **and** `isProfileComplete` so the app can route first-time users into the **onboarding flow (name/email)** vs straight to the dashboard.
- New `PUT /profile` (auth required, `UpdateProfileCommand`) — onboarding saves name/email here; `isProfileComplete` flips to true. `verify-otp` and `refresh-token` both return `isProfileComplete` so an unfinished onboarding is re-queued even when the user returns later.
- New `Vehicle` entity + `VehicleTypeEnum` (`TwoWheeler`, `FourWheeler`) and `POST /vehicles` (auth required) — vehicles are added **from inside the app (Vehicles tab)**, not the auth or onboarding flow.
- `User.FirstName`, `User.LastName`, `Email` are now nullable; new migration `MakeProfileFieldsOptional`. `AddVehicle` migration creates the `Vehicles` table.
- OTP code is returned as `DevCode` in the `send-otp` response for now (dev-friendly SMS stand-in). When a real SMS provider is wired, drop `DevCode` and return only the HTTP status.
- **Bug fix:** registered `IApplicationDbContext` in DI — it was never resolvable at runtime/design-time.
- **New:** `ICurrentUserService` (reads user id from the authenticated token) so commands like `CreateVehicle` know the caller.
- `GET /profile` (`GetProfileQuery`) — profile screen data: name, phone, `memberSince` (`CreatedAtUtc`), `isProfileComplete`, `hasVehicle`, plus booking/savings/rating fields (0 for now until Bookings/Payments land).
- `GET /vehicles` (`GetVehiclesQuery`) — the user's plates for the Vehicles tab, plus a `hasVehicle` flag.
- `POST /auth/logout` (`LogoutCommand`) — signout revokes the active refresh token server-side.
- `PUT /profile` now also updates **phone number** (`PhoneNumber` unique-checked), **Gender** (`GenderEnum`: Male/Female/Other) and **DateOfBirth** (`DateOnly`); user identity collapsed into a single **`FullName`** column (new migration `AddUserProfileDetails` migrates existing First/Middle/Last into FullName). DOB will later power birthday wishes.

### 2026-09-17 — Folder restructure (working-folder warm-up)

No business-logic changes today. The goal was to lock in the folder pattern the team will follow from now on.

- Adopted a **module-first** feature layout in the Application layer: `ParkingApp.Application/Auth/<Feature>/Commands/` (`Login`, `Register`, `RefreshToken`, `Otp`), replacing the previous flat `Features/<Feature>/Command/` shape. Handlers, validators, and response DTOs are co-located under each feature folder.
- Standardized on the plural `Commands/` folder name for command slices.
- Locked in the read/write convention: write operations under `Commands/`, GET requests under `Queries/`, and CRUD splits `Commands/` into `Create|Update|Delete/`. Every command/query carries its own FluentValidation validator + response DTO in the same folder.
- The API host lives in the `ParkingApp/` folder, hosting `ParkingApp.Api.csproj`.

**Cleanup noted during review (namespace/folder alignment — pending, non-blocking):**
- [ ] Namespaces still use `ParkingApp.Application.Features.*` (e.g. `ParkingApp.Application.Features.Login.Command`); realign to the folders, e.g. `ParkingApp.Application.Auth.Login.Commands`.
- [ ] `Auth/Otp/Command/` → rename to `Auth/Otp/Commands/` for consistency.
- [ ] Move `IOtpSender` and `ITokenService` from `Common/Interfaces/` → `Auth/Interfaces/`.
- [ ] Move `ISender`, `IRequestResult`, `IRequestResultHandler` from `Common/Interfaces/` → `Common/Cqrs/`.
- [ ] Move `JwtSettings` from `Common/` → a `Configuration/` folder.
- [ ] Move `AuthDbHelper` from `Common/Helpers/` → `Auth/Shared/`.

## Business Logic (till now)

> Read-first section — skim this at the start of every session before touching code. If a flow isn't written here, it isn't decided yet.

**Parkwo in one line:** one app, one account, several hats — the same `User` is a **rider**, a **parking provider**, and a **company admin**, and a provider owner also acts as **gate staff** at their own barrier, with no role or app switching (Pathao rider + pillion model). The hat is decided per action, not per login. Parkwo itself is also a (free, non-bookable) supplier, and bookings exist **with or without** a rider account.

### Hat 1 — Rider (demand): register → find → book → pay → park → exit

1. OTP login/registration (phone-first), then onboarding (`PUT /profile`).
2. Register vehicle from the Vehicles tab (`GET /vehicles/init` → `POST /vehicles`: category Scooter/Motorcycle/CarJeepVan + brand/model/color for identification).
3. Submit driving license — **optional, and not required to park** (`GET /licenses/init` → `POST /licenses` multipart with front/back photos; starts `Pending`, BackOffice verifies it for record). Booking and payment never check it; the license is kept for a future ride-rental feature.
4. Find parking: `GET /facilities/nearby` (per type `available/occupancy/price`). By default it is "parkings near me" — every `Verified` lot **and** Parkwo's free markers within a fixed **1 km** (`Nearby: NearMeRadiusKm`, server config — not a client parameter), nearest first. Passing a `query` switches to **search**: name/address only, matched with case and spaces ignored, and with **no distance filter** (so Boudha can find Durbarmarg) — `latitude`/`longitude` then only supply the distance shown and break ties. `vehicleType` narrows both modes to lots with a space of that type still free. In every case `available` is `occupancy` **minus every space already spoken for in the pin's window** — a paid booking that overlaps `[now, now + 1h)` (in progress, or starting within the hour) plus an unexpired `PendingPayment` hold — so the feed can never advertise a space the booking gate would 409, and a booking later today no longer hides a lot that is free now. The same subtraction feeds the owner dashboard (`GET /facilities`). The `vehicleType` mode drops a lot whose remaining count of that type has hit zero. Parkwo's own public **free** parkings (`isFree = true`, price 0) ride along as markers only (search includes them too) — tap one for detail (`GET /free-parkings/{id}`) with no booking option. A free marker never reaches `POST /bookings`. Tapping a paid lot's pin opens a thin popup (name, address, rating, per-type availability + rate); **"View details"** (`GET /facilities/{facilityId}/detail`, optionally `?vehicleType=`) adds its description and full gallery, Verified-only.
5. Book: open the lot (`GET /bookings/init?facilityId=` → its name + the rider's vehicles **the lot can take**) and pick from the hourly grid (`GET /facilities/{facilityId}/availability?vehicleType=&date=`, today or a date up to a week ahead; green = bookable, red = full for that vehicle type). A lot that serves no space for a rider's category is never shown to them — the pin feed and the init picker both drop it — so the booking screen never greys out a type or explains a 409. Selecting several hours books the whole span as one window — and because each hour can look green while the span is not, the screen re-checks the combined window (same endpoint with `fromUtc`/`toUtc`) before submitting. Then `POST /bookings` with a UTC window (≥ 1 billable hour, hours round up, clamped 1–168). Availability is counted inside a **SERIALIZABLE** transaction against overlapping capacity-consuming bookings of the same vehicle type — two riders tapping "pay" at once cannot both win the last space. Creates an unpaid `PendingPayment` **hold** with a 10-minute `HoldExpiresAtUtc`, so an abandoned checkout releases the space automatically. An early exit frees the space immediately (`SpaceReleasedAtUtc`) and availability counts against the effective end, not the raw window end.
6. Pay: `GET /bookings/{id}/summary` (pre-payment confirmation; local times + NPR come from the server) → `POST /payments` (today Khalti: `mode` Redirect / DeepLink / FormPost). The gateway redirect alone is not enough — the app must also call `GET /payments/khalti/return` to force reconciliation, then poll until the booking leaves `PendingPayment`. The amount is always the server-side snapshot, never client-supplied.
7. Show the pass: `GET /bookings/{id}/pass` → `passToken` QR, valid across the booking window (400 while `PendingPayment`). `POST .../pass/rotate` prints a new token and invalidates every older QR (`PassNonce`).
8. Gate in/out: **one endpoint, `POST /gate/entry-exit`** (staff phone at the gate). The booking's own state picks the direction — `Confirmed`/`Active` → Entry (activates the stay, records `EnteredAtUtc`), `Completed` → Exit — so there is no mode button a tired attendant can press wrong. Both scans run SERIALIZABLE against double-tap races. Entry refusals say whether the window hasn't opened, has lapsed, or isn't paid; exit distinguishes already-closed / not-paid / never-checked-in.
9. Exit: the booking is `Completed`, the space is released at the scan (`SpaceReleasedAtUtc`), and the stay is measured from the actual entry scan (`EnteredAtUtc`), not the window (`actualStayMinutes`). If the stay exceeds the window beyond the grace, an overstay charge (`OverstayBillableHours`, `OverstayAmountPaisa`) is **snapshotted onto the booking in the same transaction as the exit** — one frozen number for staff, rider and gateway. No overstay → case closed, nothing owed.
10. Overstay is a **separate debt that never mutates the booking** (it is already `Completed`): the rider pays via `POST /payments/overstay` plus its own callback `GET /payments/khalti/overstay/return` (reconciled through `OverstayPaymentStatus`). **An unsettled overstay blocks new bookings (409)** — the same "unsettled" test `CreateOverstayPaymentCommand` uses, so the two can't disagree. `GET /bookings/{id}/transactions` merges prepaid + overstay payments into one history.

### Hat 2 — Provider (supply): land → provider → facility → verified

1. Rider with land calls `POST /parking-providers` (`Individual` — one per account, no org needed).
2. App immediately asks for the facility: `POST /facilities` (name, address, lat/long, description).
3. Occupancy/images follow at create (`twoWheelerOccupancy`, `fourWheelerOccupancy`, `landAreaSqM`, `POST .../images` multipart); later increases stage via `PUT .../capacity` pending compliance. The price is always Parkwo's (`ParkwoPricing`) — providers never propose one.
4. Compliance verifies in BackOffice (`Pending` → `Verified`); only then can riders book/review it.
5. Nothing about the `User` row changes — the rider just gains a provider profile.

### Parkwo as provider — free public parkings (display-only)

Not every lot has a landlord. Parkwo lists its own **free** parkings from BackOffice — a public convenience, not a marketplace listing. They live in their own table (`FreeParkingFacility`), carry no provider, price, approval, capacity gating or ratings, and are **never bookable**: the booking gate and the review flow are both keyed on `ApprovalStatus == Verified`, and a separate table guarantees they can never be picked up. Riders see them as `isFree` markers on the map and can open a detail page, nothing more.

- BackOffice CRUD is **one multipart request per create/update** (fields + photos together, mirroring `POST /licenses`); an edit's image set is the final state (`keepImageIds` retains, `files` appends, unlisted are deleted). Photos live under `free-parking-images/` in S3.
- Publish is a toggle (`isActive`); delete is a **soft delete that surfaces nowhere** — list, detail and the rider map all hide it. Detail returns active *and* inactive rows and 404s a deleted one.
- In `GET /facilities/nearby` a free lot carries `isFree = true`, price `0`, an informational (never-gated) occupancy and a `Verified`-style approval so the same list can render it beside paid pins. Free lots are matched by free-text search too.

### Hat 3 — Company (fleet demand): register → approval → employee subscriptions

1. Rider as company owner calls `POST /organizations` (name, registrationNumber unique, contactNumber, address); caller becomes `Owner`.
2. Compliance checks the profile from BackOffice; on approval the company can book parking **subscriptions for all its employees**.
3. Step 2's subscription model is **decided as direction, not designed** — no subscription/employee-booking code exists. Open questions before Phase 4: whose vehicle, whose wallet, who may book on the company's behalf (`Owner`? `Admin`?).

### Hat 4 — Gate staff: every scan, plus the walk-in desk (create → pay → verify → pass → exit)

Gate staff are a **first-class identity**, not an app user: a `Staff` row created by BackOffice, tied to one facility, logging into the staff app with an email + BackOffice-generated password (changed on first login; PIN/fingerprint are only a local unlock of the stored refresh token). Because the gate is always staffed by Parkwo staff, **every** gate action is attributed to a staff member — an online rider's entry/exit scan (`EnteredByStaffId`/`ExitedByStaffId`) as much as a walk-in (`OpenedByStaffId`). Provider owners and org members have no scan rights.

The walk-in desk is one flow on the same staff app: a rider arrives at a barrier without the app. Gate staff open a booking **for them** — no sign-up, no synthetic account. The booking is a real reservation (same hold, same availability gate, same pass, same overstay math as an app booking); only its owner columns are empty, with the rider's name/phone/plate kept as unverified snapshots.

1. Open: `POST /walkins` (vehicle type, hours, rider name, phone **and plate** — all required) → an unpaid `PendingPayment` hold via the shared SERIALIZABLE availability gate.
2. Pay: `POST /walkins/{id}/pay` returns a gateway pay-URL the staff device shows as a dynamic QR; the rider scans it with any phone. If the webhook is slow, `POST /walkins/{id}/verify-payment` settles it on the staff member's visual confirmation (audited with who/when), **admits the vehicle and starts the paid clock** — the rider is already at the barrier, so the acknowledgement *is* the entry.
3. Pass: `GET /walkins/{id}/pass` gives the staff device the **same signed pass** an app rider gets, issued **after** entry is recorded, so it is an **exit** pass only; the rider photographs it and shows it on the way out.
4. Out — QR works: scan it as usual. QR fails (blurry, cracked, dead phone): `GET /walkins/lookup?facilityId=&phone=` searches **today's** walk-ins at this facility under that number and returns the full creation snapshot; staff match the plate, then `POST /walkins/{id}/exit` closes the stay with no scan at all. Either way the overstay snapshot comes from the same `Complete()`.

### Hat 5 — Staff password email, and why booking/OTP were never emailed

Staff creation and password reset hand out a **generated password as the only copy of it** (the database holds just the hash). Until now nothing delivered it: `IEmailSender` had one implementation, `ConsoleEmailSender`, registered unconditionally, which logs the message and returns. A staff member created on a deployed server was therefore created successfully and never told their password — recoverable only by reading the server's own logs.

That is now a configuration choice, the same shape as Khalti:

| Setting | Effect |
| --- | --- |
| `Email:Provider` = `Resend` | `ResendEmailSender` — delivery over Resend's HTTP API on **https://api.resend.com/emails** |
| `Email:Provider` = `Smtp` (or a bare `Email:Host`) | `SmtpEmailSender` — real delivery over a relay |
| Neither set (default) | `ConsoleEmailSender` — logs the message; local development needs no mail account |
| A required setting missing for the chosen provider | **startup error** — a half-configured server must not quietly move generated passwords back into the logs |

**Why both transports exist.** SMTP is the normal answer, and it is what this was first written as. It does not work on Render: they drop outbound traffic to ports **25, 465 and 587** on every plan, as an anti-spam policy with no opt-out. The failure is a **silent packet drop**, not a rejection — `SmtpClient` sits in the TCP handshake until the timeout fires, so it presents as `SmtpException: The operation has timed out` with a stack trace that never reaches TLS or authentication. No value of `Email__Host`, `Email__Port`, `Email__UserName`, `Email__Password` or `Email__From` can fix it, because the block is below the application. HTTPS on 443 is not blocked, which is the whole reason for the API transport. `SmtpEmailSender` is kept rather than deleted: on a host that permits outbound submission it is the simpler path, and nothing else in the codebase changed to add Resend — both sit behind the same `IEmailSender` seam.

**Resend requires a verified sender.** The `Email:From` address must be on a domain verified in the Resend account via DNS (SPF + DKIM records), which is why a public address such as `gmail.com` cannot be used there — Resend will not send as a domain it cannot prove the customer controls. Replies are pointed at a real inbox with `Email:ReplyTo`, since the verified sender is typically a `noreply@` address nobody reads.

Both senders send plain text, one message per call, and log only recipient and subject; each carries its own timeout through the cancellation token, since `SmtpClient.Timeout` does not apply to the async send and an unreachable relay or API must fail the admin's request rather than pin it open. A non-2xx from Resend is read and thrown with the API's own message — `domain is not verified`, `API key is invalid` — which is the difference between a one-line fix and another round of guessing.

**A failed send never costs you the account.** The staff row is created first and the email is attempted afterwards: an undelivered password is not an error to roll back, it is the case the **Resend Invite** button exists for. `POST /backoffice/staff` returns the outcome inline as `passwordEmailSent`, so the operator sees immediately that the mail did not go out. Worse, recreating the same person would be refused as a duplicate email, so discarding the row would be the wrong recovery anyway.

**Resend Invite** (`PUT /backoffice/staff/{id}/resend-invite`) generates a **new** password and emails it — the original cannot be re-sent, because the database only ever held its hash, so the password that failed to arrive simply stops working. It is deliberately a separate route from the reset, and legal only while the invite is outstanding: once the staff member has set their own password a locked-out colleague is a **reset**, and answering that with a resend would mint a fresh credential for an established account. It returns `409` in that case. The two also differ in what a failed delivery leaves behind — the resend rotates first (`MustChangePassword = true` keeps the account on a Parkwo-issued secret, and the caller has already told us the old one was no good), while the reset keeps the same posture.

Both flows go through `StaffPasswordDelivery`, which reports `Sent`/`Failed` and never throws: the account is already persisted by then, and a 502 would read as "nothing was saved". The failure is logged with the provider's own message and stays out of the response, since an admin can do nothing with relay internals.

**The Resend button needs no new state.** Its visibility rule is `MustChangePassword == true` — shown while the credential is still Parkwo's generated secret, hidden the moment the staff member replaces it on first login. That flag already meant "the invite is outstanding", so there is no invite-status column and no migration. It is exposed on both `GET /backoffice/staff` rows and `GET /backoffice/staff/{id}`, so a stranded invite is visible in the list, not only on the detail screen.

**Anything a secret was ever logged through is burned.** The console sender writes the password into the log stream, so a deployment that ran on it has plaintext passwords in its logs (and in Elasticsearch where `Elastic:Url` is set). Rotating those staff members with Resend Invite is the fix, not deleting the logs.

For OTP, the code is returned in the `send-otp` response as `devCode` only in Development (gated on `Otp:ExposeDevCode`, forced off outside Development). Production uses NestSMS over HTTPS; the console OTP sender logs the code for local hosts. No email was ever involved in booking.
5. Overstay: `POST /walkins/{id}/overstay-pay` + `POST /walkins/{id}/verify-overstay` settle it on the staff device, since the rider has no account to pay from.

### Rules that must not break

- **One user, many profiles.** Hats are rows (`ParkingProvider`, `UserOrganization`), never a role switch on the user.
- **Phone is identity.** OTP-time row is found by request phone (`PUT /profile`: 404 on unknown number, 403 when the number isn't the token owner's); email is unique-checked.
- **Ownership gating.** Facility writes require `ProviderOwnership`: direct `OwnerUserId`, or `Owner` role on the owning org.
- **Approval gates supply, never demand.** Riders need no KYC; orgs/facilities trade only after `Verified`. Licenses are verified **for record only** — nothing a rider does in parking is gated on one.
- **Uniqueness:** plate per account; `registrationNumber` global; `licenseNumber` global + one license per user; one `Individual` provider per user; one provider per org; one review per rider per facility (and only on `Verified` facilities).
- **Single gate, direction from state.** `POST /gate/entry-exit` derives Entry vs Exit from `BookingStatusEnum` (`GateRules.DirectionFor`) — the client never picks a mode. The same `passToken` scans in first, then out; `facilityId` in the body is an authorization check, not a decoration.
- **Overstay never touches the booking.** The booking is `Completed` and the space freed at exit; the overstay is a row in `OverstayPayments`. A paid/refunded overstay payment clears the debt; the "unsettled" test is identical in the create-booking gate and in `CreateOverstayPaymentCommand`.
- **Walk-ins have no account, by design.** `Booking.UserId`/`VehicleId` are nullable and a walk-in's identity is unverified snapshots only — never a synthetic `User`/`Vehicle`, never a link to a real account. Name, phone and plate are all required at the gate; the phone is the lookup key for the exit fallback and the plate is what staff match the vehicle against, neither ever an authentication factor. Every walk-in handler re-authorises the caller as gate staff (`GateAccess`), and the walk-in uses the same pass, availability gate and overstay math as an app booking.
- **Staff are the gate, and only staff.** Gate scan and walk-in rights require a live `Staff` row assigned to the facility (active, not soft-deleted) — never a rider account, provider owner or org member. The generated first password cannot open the gate: operational routes are gated until it is changed. PIN/fingerprint never reach the server; the refresh token is the only session, which is what makes the password a daily login. Every scan and manual settlement records the staff id, so gate history is attributable to a person.
- **Availability never lies, and it is windowed.** Every availability feed — `nearby`, owner list/detail, and the booking grid — answers for a specific window and subtracts the same set the booking gate counts: `PendingPayment` holds that haven't lapsed, plus `Confirmed`/`Active` bookings **that overlap that window**, up to their effective end. A map pin asks for `[now, now + 1h)`; the grid asks one hour at a time. So the app can never advertise a space the gate would refuse, and a booking later today never hides a lot that is free now. Early exits and lapsed holds release the space lazily; the rule lives once in `FacilityAvailability` over the pure `BookingAvailability` math.
- **Free parkings are display-only.** Parkwo's own free parkings are a separate table with no provider, price, approval or capacity gate, and are never bookable; soft-deleted rows surface nowhere. They appear on the map as `isFree` markers and have a detail read only.
- **Search ignores distance; distance only sorts.** In `GET /facilities/nearby` a `query` filters by name/address alone (case and spaces ignored) across the whole country, so free-text search is never silently limited to the 1 km "near me" ring; `latitude`/`longitude` only measure each hit and break ties. Both modes subtract live bookings for the pin's `[now, now + 1h)` window through the same `FacilityAvailability` rule, so search and map never disagree with the booking gate.
- **SERIALIZABLE where races cost money.** Availability counting on create, and both gate scans — two taps must not both admit on entry, both close on exit, or both record an overstay.
- **Amounts are server-frozen snapshots.** Booking total at create, overstay charge at the exit scan — the client and gateway agree on one number; the gateway is never told a client-supplied amount.
- **The server clock is the billing clock.** UTC goes in, pre-formatted local time comes out. Skewed gate scanners cannot shorten a stay — `ScannedAtUtc`/`EnteredAtUtc` are server times.
- **Passes are re-issued, not edited.** `passToken` = signature + nonce; rotating kills every older QR; too-early, lapsed, unpaid and wrong-lot scans are refused with distinct messages.
- **Write responses are ids** (`Guid`/`Unit` — display data always comes from the `GET`s).

### Built vs planned (2026-10-11)

- Built: OTP auth, onboarding, vehicles (+ brand/model/color/category, dropdown inits), driving-license submission + license queue (record-only, no booking gate), org/provider/facility (occupancy)/images/reviews + capacity-approval, **nearby map + name/address search**, **honest availability** (every feed subtracts the live bookings that overlap the window it is answering for; pins report the next hour), **booking availability grid** (`GET /facilities/{id}/availability` — hourly Kathmandu slots, green/red, plus a single-window check) + **booking init** (parking name + per-type occupancy + the rider's vehicles the lot can take) + **rider facility detail** (`GET /facilities/{id}/detail` — description + gallery + per-type rate, Verified-only, unsupported category hidden), **Parkwo-listed free parkings** (display-only map markers, BackOffice CRUD, never bookable), **booking + 10-min hold + availability**, **QR pass + rotation**, **single-gate entry/exit scan**, **Khalti payment + return-reconcile + payment history**, **overstay settlement** (summary, payment, separate callback, new-booking block while unsettled), **walk-in desk** (staff-opened no-account bookings: hold → dynamic-QR pay → manual verify → shared pass → QR or phone-lookup exit → overstay settlement), **gate staff identities** (BackOffice CRUD + generated-password email + forced first change, staff-app login/refresh/change-password + `GET /staff/profile`, staff-only scans with per-scan staff attribution).
- Planned: more payment gateways (eSewa/IME/Fonepay), company employee subscriptions + on-behalf booking rules, Redis-backed availability/locks, real SMS OTP, real email delivery (SMTP/SES) behind `IEmailSender`.

## Tech Stack

| Layer | Technology |
|---|---|
| Language | C# (.NET 10.0) |
| Web Framework | ASP.NET Core Web API |
| ORM | Entity Framework Core 10 |
| Database | PostgreSQL 17 + PostGIS 3.5 |
| Auth | JWT (access + refresh tokens) + OTP verification |
| Caching | Redis 7 (provisioned, not yet wired) |
| Storage | Amazon S3, private bucket, presigned links |
| Containerization | Docker Compose |
| Testing | xUnit 2.9 |

## Project Structure

```
ParkingApp/
├── ParkingApp/                      # API host (Program.cs, endpoint groups, middleware)
├── ParkingApp.Application/          # Feature logic (commands, handlers, validators, responses) + contracts
├── ParkingApp.Domain/               # Entities, base classes, enums (zero dependencies)
├── ParkingApp.Infrastructure/       # EF Core, auth/OTP services, CQRS sender, DI registration
├── ParkingApp.Tests/                # Unit tests
├── docker-compose.yml               # Local dev infrastructure
└── ParkingApp.slnx                  # Solution file
```

### Application Layer Folder Pattern (standard going forward)

One folder per feature, grouped under its module (e.g. `Auth/`). The folder tree should make a feature's whole surface visible without opening files:

- `Commands/` — every **write** operation (POST / PUT / PATCH / DELETE)
- `Queries/` — every **read** operation (GET). If a simple action is still write-only, it lives under `Commands/` alone.
- **CRUD** — split `Commands/` into `Create/`, `Update/`, `Delete/` subfolders; the matching reads go under `Queries/`.
- Every command/query folder carries its own FluentValidation validator and response DTO next to the record + handler.

```
ParkingApp.Application/
├── Auth/                            # Feature module
│   ├── Otp/                           # OTP-driven auth (registration + login)
│   │   └── Command/
│   │       ├── SendOtpCommand.cs          # record + handler (co-located)
│   │       ├── SendOtpCommandValidator.cs
│   │       ├── SendOtpResponse.cs
│   │       ├── VerifyOtpCommand.cs
│   │       ├── VerifyOtpCommandValidator.cs
│   │       └── VerifyOtpResponse.cs
│   ├── RefreshToken/
│   │   └── Commands/                   # RefreshTokenCommand(.Validator/.Response).cs
│   └── <Feature>/                      # CRUD example (e.g. Profile) -- future
├── Profile/                        # Feature module
│   ├── Commands/
│   │   └── Update/
│   │       ├── UpdateProfileCommand.cs
│   │       ├── UpdateProfileCommandValidator.cs
│   │       └── UpdateProfileResponse.cs
│   └── Queries/
│       └── GetProfile/
│           ├── GetProfileQuery.cs
│           └── GetProfileResponse.cs
├── Vehicles/                        # Feature module
│   ├── Commands/
│   │   └── Create/
│   │       ├── CreateVehicleCommand.cs
│   │       ├── CreateVehicleCommandValidator.cs
│   │       └── CreateVehicleResponse.cs
│   └── Queries/
│       └── GetVehicles/
│           ├── GetVehiclesQuery.cs
│           └── GetVehiclesResponse.cs
│       ├── Commands/
│       │   ├── Create/
│       │   │   ├── Create<Feature>Command.cs
│       │   │   ├── Create<Feature>CommandValidator.cs
│       │   │   └── Create<Feature>Response.cs
│       │   ├── Update/
│       │   │   ├── Update<Feature>Command.cs
│       │   │   ├── Update<Feature>CommandValidator.cs
│       │   │   └── Update<Feature>Response.cs
│       │   └── Delete/
│       │       ├── Delete<Feature>Command.cs
│       │       ├── Delete<Feature>CommandValidator.cs
│       │       └── Delete<Feature>Response.cs
│       └── Queries/                    # read side; GET requests go here, not Commands
│           ├── Get<Feature>Query.cs
│           ├── Get<Feature>QueryValidator.cs
│           └── Get<Feature>Response.cs
├── Common/
│   ├── Helpers/                        # AuthDbHelper.cs (TODO: move to Auth/Shared/)
│   ├── Interfaces/                     # IApplicationDbContext, ISender, IRequestResult(+Handler), IOtpSender, ITokenService, ICurrentUserService
│   ├── JwtSettings.cs                  # (TODO: move to Configuration/)
│   └── Result.cs
└── ParkingApp.Application.csproj
```

### Architecture

Clean Architecture with dependency direction:

```
Domain <- Application <- Infrastructure <- Api
```

- **Domain**: Entities (`User`, `Otp`, `RefreshToken`), base classes, enums. No dependencies.
- **Application**: CQRS contracts (`IRequestResult<TRequest, TResponse>`, `IRequestResultHandler<TRequest, TResponse>`, `ISender`), module-first feature slices under `Auth/<Feature>/Commands/` (`Login`, `Register`, `VerifyOtp`, `RefreshToken` -- each folder contains the command record + handler, validator, and response DTO), `IApplicationDbContext`, `Result<T>` wrapper. Depends only on Domain + EF Core abstractions.
- **Infrastructure**: EF Core DbContext (`ApplicationDbContext`), CQRS `Sender` implementation, `ITokenService`/`IOtpSender` implementations, JWT config, DI registration. Depends on Application + Domain.
- **Api**: Minimal API endpoint groups (`Apis/AuthApi.cs`, `Infrastructure/EndpointGroupBase.cs`, `Infrastructure/EndpointGroupExtensions.cs`), `Program.cs`, middleware. Depends on all.

## Completed Work

### 1. Project Foundation

**Files:**
- `ParkingApp/Program.cs` -- Wired up `AddInfrastructure()`, added `UseAuthentication()` middleware
- `ParkingApp.Infrastructure/DependencyInjection.cs` -- Registers DbContext (with PostGIS), JWT auth, all services
- `ParkingApp.Infrastructure/Persistence/ApplicationDbContext.cs` -- DbSets for `Users`, `Otps`, `RefreshTokens`

### 2. Domain Entities

#### User (`ParkingApp.Domain/User.cs`)
| Property | Type | Constraints |
|---|---|---|
| FullName | string? | Optional (collected later via profile), max 200 |
| PhoneNumber | string | Required, max 20, **unique** |
| Email | string? | Optional (collected later via profile), max 255, **unique** |
| Gender | GenderEnum? | Male (1), Female (2), Other (3) |
| DateOfBirth | DateOnly? | `date`, birthday wishes later |
| IsPhoneVerified | bool | Default false |
| ProfileImageUrl | string? | Optional, max 500 (S3 `profile-images/` URL, via `POST /profile/picture`) |
| RefreshTokens | ICollection\<RefreshToken\> | Navigation |

All entities inherit from `AuditableEntity` which provides `Id` (Guid via `Guid.CreateVersion7()`), `CreatedAtUtc`, `UpdatedAtUtc`, `CreatedBy`, `UpdatedBy`.

Enum convention: **all enums start at 1**. Every member carries a `[Description]` (e.g. `GenderEnum.Male -> "Male"`, `VehicleTypeEnum.TwoWheeler -> "Two wheeler"`). API responses keep the raw enum value (`Gender = 1`) **and** an adjacent human-readable field (`GenderDescription = "Male"`) via the `EnumExtensions.ToDescription()` helper.

#### Otp (`ParkingApp.Domain/Otp.cs`)
| Property | Type | Constraints |
|---|---|---|
| PhoneNumber | string | Private set, max 20 |
| Code | string | Private set, max 6 |
| Purpose | OtpTypeEnum | Registration, Login, ChangePhoneNumber, DeleteAccount |
| Status | OtpStatusEnum | Pending, Verified, Expired, Cancelled |
| Channel | OtpChannelEnum | Always `Sms` — decided by `SendOtpCommandHandler`, not client-supplied |
| ExpiresAtUtc | DateTimeOffset | Required |
| VerifiedAtUtc | DateTimeOffset? | Optional |
| AttemptCount | int | Default 0 |

Domain methods:
- `Otp.Create(phoneNumber, code, purpose, channel, expiresInMinutes)` -- Factory method
- `otp.Verify(code)` -- Validates code, increments attempts, marks verified or expired
- `otp.HasExceededMaxAttempts(maxAttempts = 5)` -- Check if locked out
- `otp.Cancel()` -- Cancels pending OTPs

#### RefreshToken (`ParkingApp.Domain/RefreshToken.cs`)
| Property | Type | Constraints |
|---|---|---|
| UserId | Guid | FK to User, cascade delete |
| Token | string | Private set, max 512, **unique** |
| ExpiresAtUtc | DateTimeOffset | Required |
| RevokedAtUtc | DateTimeOffset? | Optional |
| ReplacedByToken | string? | Optional, max 512 |
| RevokedReason | string? | Optional, max 256 |

Domain methods:
- `RefreshToken.Create(userId, token, expiresInDays)` -- Factory method
- `refreshToken.Revoke(reason, replacedByToken)` -- Marks as revoked
- `IsExpired`, `IsRevoked`, `IsActive` -- Computed properties

#### Vehicle (`ParkingApp.Domain/Vehicle.cs`)
| Property | Type | Constraints |
|---|---|---|
| VehicleType | VehicleTypeEnum | TwoWheeler (1), FourWheeler (2) — spot-size class |
| VehicleCategory | VehicleCategoryEnum | Scooter (1), Motorcycle (2), CarJeepVan (3) — must agree with VehicleType |
| Name | string | Required, max 100 |
| VehicleNumber | string | Private set, max 20, normalized to uppercase |
| Brand | string | Required, max 100 (e.g. "Bajaj") |
| Model | string | Required, max 100 (e.g. "NS200") |
| Color | string | Required, max 50 (e.g. "white") |
| UserId | Guid | FK to User, cascade delete |
| User | User? | Navigation property |

Domain methods:
- `Vehicle.Create(userId, vehicleType, vehicleCategory, name, vehicleNumber, brand, model, color)` -- Factory method; trims and uppercases the plate
- One user can own multiple vehicles (bike + car); plate validation lives in `CreateVehicleCommandValidator` (accepts Latin + Devanagari characters)
- License coverage lives in `LicenseCoverage` (`ParkingApp.Domain/Common/Enums/LicenseCoverage.cs`): `Covers(held, vehicle)` (Scooter ← K/A/A1, Motorcycle ← A/A1, CarJeepVan ← B) and `MatchesSpotType(type, category)` (category must agree with spot size)

#### DrivingLicense (`ParkingApp.Domain/DrivingLicense.cs`)
One row per user (mirrors the DoTM smart card — categories accumulate over time). Starts `Pending`; compliance verifies via BackOffice (queue pending — next step).

| Property | Type | Constraints |
|---|---|---|
| UserId | Guid | FK to User, cascade delete, **unique** (one license per account) |
| LicenseNumber | string | Required, max 30, normalized to uppercase, **unique** globally |
| Categories | List\<LicenseCategoryEnum\> | Required, distinct (K/A/A1/B — Postgres `integer[]`) |
| FrontImageUrl / BackImageUrl | string | Required, max 500 (S3 `license-images/` URLs) |
| ExpiryDate | DateOnly | Required, must be future (`yyyy-MM-dd`) |
| ApprovalStatus | ApprovalStatusEnum | Pending (1, default), Verified, UnderReview, Rejected |

Domain methods:
- `DrivingLicense.Create(userId, licenseNumber, categories, frontImageUrl, backImageUrl, expiryDate)` -- Factory method (Pending)
- `license.Resubmit(...)` -- Replaces card details after a rejection and resets to Pending

#### Organization (`ParkingApp.Domain/Organization.cs`)
A **business client** (e.g. an office renting parking for its employees). Created by a `User` (the owner), which ties into `UserOrganization` membership so one person can be an authorized person on multiple companies without changing their own identity.

| Property | Type | Constraints |
|---|---|---|
| Name | string | Required, max 200 |
| RegistrationNumber | string | Required, max 100, **unique** |
| ContactNumber | string | Required, max 20 |
| Address | string | Required, max 300 |
| OwnerUserId | Guid | FK to User, restrict delete |
| ApprovalStatus | ApprovalStatusEnum | Pending (1, default), Verified, UnderReview, Rejected |
| Members | ICollection\<UserOrganization\> | Navigation property |
| ParkingProvider | ParkingProvider? | 0..1 provider profile (company can be a provider) |

#### UserOrganization (`ParkingApp.Domain/UserOrganization.cs`)
Membership join table — links a `User` to an `Organization` with a role (composite PK `{ UserId, OrganizationId }`).

| Property | Type | Constraints |
|---|---|---|
| UserId | Guid | Part of composite PK, FK to User |
| OrganizationId | Guid | Part of composite PK, FK to Organization |
| Role | OrganizationRoleEnum | Owner (1), Admin (2), Monitor (3), default Monitor |
| JoinedAtUtc | DateTimeOffset | Required |

#### ParkingProvider (`ParkingApp.Domain/ParkingProvider.cs`)
The **supply side** — whoever runs a parking operation, whether a person (land owner, garage operator) or a company (a mall, fuel-pump chain). One profile per owner (unique `OwnerUserId`/`OwnerOrganizationId`); a `User` or `Organization` references it via navigation.

| Property | Type | Constraints |
|---|---|---|
| ProviderType | ProviderTypeEnum | Individual (1), Company (2) |
| OwnerUserId | Guid? | FK to User, cascade delete, **unique** |
| OwnerOrganizationId | Guid? | FK to Organization, cascade delete, **unique** |
| OwnerUser / OwnerOrganization | nav | Exactly one set (person or company) |

#### BackOfficeUser (`ParkingApp.Domain/BackOfficeUser.cs`)
An internal Parkwo admin/compliance account — password login only (no OTP). Seeded `SuperAdmin` account: `superadmin@gmail.com` / `P@ssw0rd`.

| Property | Type | Constraints |
|---|---|---|
| UserName | string | Required, max 100, **unique** |
| FullName | string | Required, max 200 |
| Email | string | Required, max 255, **unique** |
| PasswordHash | string | Required, max 512 (PBKDF2) |
| IsActive | bool | Default true |
| LastLoginAtUtc | DateTimeOffset? | Optional |

#### ParkingFacility (`ParkingApp.Domain/ParkingFacility.cs`)
A single parking location a provider runs. Created by the provider's owner; each facility carries an `ApprovalStatus` the compliance team verifies against (claimed occupancy vs land area included). No bay rows — capacity is declared counts.

| Property | Type | Constraints |
|---|---|---|
| ProviderId | Guid | FK to ParkingProvider, cascade delete |
| Name | string | Required, max 200, unique per provider |
| Description | string? | Optional, max 1000 |
| Address | string | Required, max 300 |
| Latitude / Longitude | double? | Optional GPS (derives the PostGIS `Location` geography at create) |
| Location | Point? | Query-only PostGIS `geography(Point, 4326)`, GiST-indexed (nearby search) |
| HasMarkedParkingLot | bool | UI toggle at create (default false) — later decides seat-map vs slot-count UI |
| TwoWheelerOccupancy / FourWheelerOccupancy | int | Required, each ≥ 0, sum ≥ 1 (total claimable spaces per type) |
| LandAreaSqM | decimal? | Optional, > 0 when present (compliance plausibility base) |
| PendingTwoWheelerOccupancy / PendingFourWheelerOccupancy / PendingLandAreaSqM | — | Nullable staging columns for Verified-lot increases (live only after capacity approval) |
| ApprovalStatus | ApprovalStatusEnum | Pending (1, default), Verified, UnderReview, Rejected |
| AverageRating | double? | Denormalized aggregate, recomputed on each review |
| RatingCount | int | Denormalized review count, default 0 |
| Images | ICollection\<ParkingFacilityImage\> | Navigation |
| Reviews | ICollection\<ParkingFacilityReview\> | Navigation |

#### ParkingFacilityImage (`ParkingApp.Domain/ParkingFacilityImage.cs`)
Optional onboarding evidence. Bytes live in S3 (`parkingapp` bucket, `facilities/` prefix); the row stores the object key + metadata so compliance can review thumbnails without touching storage.

| Property | Type | Constraints |
|---|---|---|
| FacilityId | Guid | FK to ParkingFacility, cascade delete |
| FileName | string | Required, max 255 (original name) |
| Url | string | Required, max 500 (S3 object key; older rows hold a full URL) |
| ContentType | string | Required, max 100 |
| SizeInBytes | long | Required |
| SortOrder | int | Required (upload order) |

#### ParkingFacilityReview (`ParkingApp.Domain/ParkingFacilityReview.cs`)
One row per rider review (the standard pattern: aggregate on the facility, bodies in a child table). Accepted only for a `Verified` facility; one review per rider per facility. A completed-booking check will gate this further once bookings exist (`TODO(bookings)` in the handler).

| Property | Type | Constraints |
|---|---|---|
| FacilityId | Guid | FK to ParkingFacility, cascade delete |
| AuthorId | Guid | FK to User, cascade delete |
| Rating | int | Required, 1–5 |
| Comment | string? | Optional, max 1000 |
| (FacilityId, AuthorId) | — | **Unique**: one review per rider per facility |

#### FreeParkingFacility (`ParkingApp.Domain/FreeParkingFacility.cs`)
A public, free parking place listed by Parkwo itself (BackOffice), **not** by a provider. It is display-only: it appears on the rider map as a marker but is never bookable, so it carries no provider, price, approval, capacity gating or ratings. Kept in its own table (rather than a nullable-provider `ParkingFacility`) so the booking gate and review flow — both keyed on `ApprovalStatus == Verified` — can never pick one up.

| Property | Type | Constraints |
|---|---|---|
| Name | string | Required, max 200 |
| Description | string? | Optional, max 1000 |
| Address | string | Required, max 300 |
| Latitude / Longitude | double | Required GPS; `SetCoordinates` derives the PostGIS point |
| Location | Point? | Query-only PostGIS `geography(Point, 4326)`, GiST-indexed (nearby search) |
| TwoWheelerOccupancy / FourWheelerOccupancy | int? | Optional, ≥ 0 when present — informational only, never gated; null = unknown |
| IsActive | bool | Default true (publish toggle; riders see only active) |
| IsDeleted | bool | Default false (soft delete; never surfaced anywhere — list, detail or riders) |
| Images | ICollection\<FreeParkingFacilityImage\> | Navigation |

#### FreeParkingFacilityImage (`ParkingApp.Domain/FreeParkingFacilityImage.cs`)
Optional photos of a free parking, uploaded by BackOffice (free parkings have no owner). Mirrors `ParkingFacilityImage`; bytes live in S3 under the `free-parking-images/` prefix.

| Property | Type | Constraints |
|---|---|---|
| FreeParkingFacilityId | Guid | FK to FreeParkingFacility, cascade delete |
| FileName | string | Required, max 255 (original name) |
| Url | string | Required, max 500 (S3 object key; older rows hold a full URL) |
| ContentType | string | Required, max 100 |
| SizeInBytes | long | Required |
| SortOrder | int | Required (upload order) |

### 3. EF Core Migrations

- Initial migration generated (`20260916160931_InitialCreate`)
- Profile-optional migration generated (`20260919073552_MakeProfileFieldsOptional`) -- makes `Users` name/email nullable
- Vehicle migration generated (`20260919075251_AddVehicle`) -- creates `Vehicles` table
- Profile-details migration generated (`20260919084629_AddUserProfileDetails`) -- collapses First/Middle/LastName into `FullName`, adds `Gender` + `DateOfBirth`; existing names are migrated (not lost)
- Organization + membership + provider migration generated (`20260919094324_AddOrganizationAndParkingProvider`) -- creates `Organizations`, `UserOrganizations`, `ParkingProviders` tables
- BackOffice + approval migration generated (`20260919100539_AddBackOfficeApprovalAndSeed`) -- creates `BackOfficeUsers`, renames `ParkingProviders.VerificationStatus` -> `ApprovalStatus`, adds `Organizations.ApprovalStatus`, seeds SuperAdmin
- Parking facility + spot migration generated (`20260919103951_AddParkingFacilityAndSpot`) -- creates `ParkingFacilities` + `ParkingSpots` tables (provider-owned facilities; spots carry vehicle type + per-hour price)
- Facility images + reviews + profile picture migration generated (`20260919113358_AddFacilityImagesReviewsAndProfilePicture`) -- creates `ParkingFacilityImages`, `ParkingFacilityReviews` (unique per rider per facility); adds `AverageRating` + `RatingCount` to `ParkingFacilities`, `ProfileImageUrl` to `Users`
- Driving license + vehicle details migration generated (`20260928134240_AddDrivingLicenseAndVehicleDetails`) -- creates `DrivingLicenses` (unique `UserId`, unique `LicenseNumber`); adds `VehicleCategory`, `Brand`, `Model`, `Color` to `Vehicles` (existing rows default to `""`/`0` — re-register or wipe dev DBs)
- Facility marked-flag + location migration generated (`20260928151516_AddFacilityMarkedFlagAndLocation`) -- adds `HasMarkedParkingLot` (default false) + `Location` geography with GiST index (backfilled from lat/long for existing rows)
- Occupancy migration generated (`ReplaceSpotsWithOccupancy`) -- drops `ParkingSpots`; adds occupancy/prices/landArea/pending columns to `ParkingFacilities`
- Remove provider rates migration generated (`20261008044802_RemoveProviderFacilityRates`) -- drops per-type price columns from `ParkingFacilities` (Parkwo prices centrally; bookings keep their snapshotted rate)
- Free parking migration generated (`20261011152858_AddFreeParkingFacility`) -- creates `FreeParkingFacilities` (+ `FreeParkingFacilityImages`) for BackOffice-listed public free parkings; `Location` geography GiST-indexed, `(IsActive, IsDeleted)` index, default `true`/`false` flags
- Walk-in booking migration generated (`20261011174105_AddWalkInBooking`) -- makes `Bookings.UserId`/`Bookings.VehicleId` nullable and `Payments.UserId` nullable; adds `Bookings.IsWalkInBooking`, `WalkInRiderName`, `WalkInPhoneNumber`, `WalkInPlateNumber`, `Payments.VerifiedManuallyByUserId`/`VerifiedManuallyAtUtc`, plus index `IX_Bookings_Facility_WalkIn_Status` (staff board)
- Walk-in overstay migration generated (`20261011174823_AddWalkInOverstayPayments`) -- makes `OverstayPayments.UserId` nullable; adds `VerifiedManuallyByUserId`/`VerifiedManuallyAtUtc`
- Creates 12 tables: `Users`, `Otps`, `RefreshTokens`, `Vehicles`, `DrivingLicenses`, `Organizations`, `UserOrganizations`, `ParkingProviders`, `BackOfficeUsers`, `ParkingFacilities`, `ParkingFacilityImages`, `ParkingFacilityReviews`
- PostGIS extension enabled
- Unique indexes on `Users.PhoneNumber`, `Users.Email`, `RefreshTokens.Token`
- FK index on `RefreshTokens.UserId`
- Fluent API configurations in `ParkingApp.Infrastructure/Persistence/Configurations/`

### 4. JWT Authentication

#### Configuration (`ParkingApp.Application/Common/JwtSettings.cs`, namespaced `ParkingApp.Application.Configuration`)
Settings loaded from `appsettings.json` under the `Jwt` section:
```json
{
  "Jwt": {
    "Secret": "...",
    "Issuer": "ParkingApp",
    "Audience": "ParkingApp.Mobile",
    "AccessTokenExpirationMinutes": 30,
    "RefreshTokenExpirationDays": 30
  }
}
```

JWT claims include: `sub` (user ID), `jti` (unique token ID), `email`, `phone_number`, `full_name`.

#### Token Service (`ParkingApp.Infrastructure/Auth/TokenService.cs`)
- `GenerateAccessToken(user)` -- Creates signed JWT with claims
- `GenerateRefreshToken()` -- Returns 64-byte random base64 string

### 5. CQRS Auth Commands

The auth flow is built with **CQRS**: every write operation is a command, dispatched to a dedicated handler. The infrastructure mirrors a MediatR-style `IRequestResult<TIn, TOut>` pattern.

**CQRS infrastructure (files in `ParkingApp.Application/Common/Interfaces/`, namespaced `ParkingApp.Application.Common.Cqrs`):**
- `IRequestResult<TRequest, TResponse>` -- Marker for commands/queries; the request type carries the response type
- `IRequestResultHandler<TRequest, TResponse>` -- Handler contract: `Task<Result<TResponse>> Handle(TRequest request, CancellationToken)`
- `ISender` (`Send`) -- Routes a request to its handler (unified for both commands and queries)

**Sender (`ParkingApp.Infrastructure/Cqrs/Sender.cs`)** resolves the matching handler from DI and invokes it. Each auth feature is a vertical slice under `ParkingApp.Application/Auth/<Feature>/Commands/` -- the positional-record command and its `<Command>Handler` class live together in one file, with a validator and response DTO alongside. Shared OTP/token DB helpers live in `ParkingApp.Application/Common/Helpers/AuthDbHelper.cs` (namespaced `Features.Shared`; to be moved to `Auth/Shared/`). Persistence in handlers goes through `IApplicationDbContext` (`ParkingApp.Application/Common/Interfaces/`).

**Feature slices (`ParkingApp.Application/Auth/<Feature>/Commands/`):**
- `SendOtp` -- `SendOtpCommand` + `SendOtpCommandHandler`, `SendOtpCommandValidator`, `SendOtpResponse` (one endpoint covers registration and login via `Purpose`)
- `VerifyOtp` -- `VerifyOtpCommand` + `VerifyOtpCommandHandler`, `VerifyOtpCommandValidator`, `VerifyOtpResponse`
- `RefreshToken` -- `RefreshTokenCommand` + `RefreshTokenCommandHandler`, `RefreshTokenCommandValidator`, `RefreshTokenResponse`

**Handlers:**
- `SendOtpCommandHandler` -- Derives purpose server-side (Login if the number exists, Registration otherwise), cancels old pending OTPs, generates + stores a new OTP (purpose/status/channel tracked), sends it via `IOtpSender`, returns `DevCode` for dev testing
- `VerifyOtpCommandHandler` -- Validates the latest pending OTP (max 5 attempts, expiry); then resolves the account by phone number: unknown number → creates a phone-only account (registration), known number → login; marks phone verified; issues JWT access + refresh tokens; sets `IsNewUser` for onboarding
- `RefreshTokenCommandHandler` -- Rotates refresh token; if a revoked token is reused, revokes ALL user tokens (theft detection)
- `CreateVehicleCommandHandler` -- (auth required) Registers a user's vehicle via `ICurrentUserService`; rejects duplicate number plates on the same account; validates `VehicleCategory` agrees with `VehicleType`; rejects (409) when the user holds a **Verified** license whose categories don't cover the vehicle (no/unverified license → allowed; there is no booking-time license gate)
- `CreateDrivingLicenseCommandHandler` -- (auth required) Submits the DoTM license (number unique-checked globally, expiry must be future); one active submission per account (409 when Pending/Verified); a `Rejected` license may be resubmitted (row reset to Pending, old photos deleted best-effort via `IFileStorage`)
- `UpdateProfileCommandHandler` -- (auth required) Completes the onboarding step; finds the OTP-time row by the request `PhoneNumber` (404 if changed/unknown), then requires it to belong to the token owner (403 on mismatch — blocks cross-account overwrites), saves name/email/gender/DOB (all mandatory), unique-checks email, returns `IsProfileComplete`.

### 6. API Endpoints

Endpoints are defined as **minimal API endpoint groups** (`ParkingApp/Apis/AuthApi.cs` inheriting `EndpointGroupBase` in `ParkingApp/Infrastructure/`). Each endpoint sends its command through `ISender` via `ExecuteCommand<TCommand, TResponse>`, which runs a registered FluentValidation validator (if any) and maps the `Result<T>` to a response. Groups are auto-discovered by `app.MapEndpoints()` in `Program.cs`.

| Method | Route | Request Body | Response | Auth |
|---|---|---|---|---|
| POST | `/api/auth/send-otp` | `SendOtpRequest` | `SendOtpResponse` | No |
| POST | `/api/auth/verify-otp` | `VerifyOtpRequest` | `VerifyOtpResponse` | No |
| POST | `/api/auth/refresh-token` | `RefreshTokenRequest` | `RefreshTokenResponse` | No |
| POST | `/api/auth/logout` | `LogoutRequest` | `LogoutResponse` | No |
| GET | `/api/profile` | — | `GetProfileResponse` | Bearer token |
| PUT | `/api/profile` | `UpdateProfileRequest` | `Guid` (user id; re-fetch via `GET /profile`) | Bearer token |
| GET | `/profile/init` | — | `{ Genders[Code, Text] }` | Bearer token |
| GET | `/api/vehicles` | — | `GetVehiclesResponse` | Bearer token |
| POST | `/api/vehicles` | `CreateVehicleRequest` | `Guid` (vehicle id; re-fetch via `GET /vehicles`) | Bearer token |
| GET | `/vehicles/init` | — | `{ VehicleTypes[Code, Text], VehicleCategories[Code, Text] }` | Bearer token |
| GET | `/licenses` | — | `DrivingLicenseResponse` (404 when nothing submitted) | Bearer token |
| POST | `/licenses` | multipart `licenseNumber, categories, expiryDate, front, back` | `Guid` (license id; re-fetch via `GET /licenses`) | Bearer token |
| GET | `/licenses/init` | — | `{ LicenseCategories[Code, Text] }` | Bearer token |
| GET | `/organizations` | — | `GetOrganizationsResponse` (user) | Bearer token |
| POST | `/organizations` | `CreateOrganizationRequest` | `Guid` (organization id) | Bearer token |
| GET | `/parking-providers` | — | `GetParkingProvidersResponse` (user) | Bearer token |
| POST | `/parking-providers` | `CreateParkingProviderRequest` | `Guid` (provider id) | Bearer token |
| GET | `/facilities` | — | `GetParkingFacilitiesResponse` (user) | Bearer token |
| GET | `/facilities/nearby?latitude=&longitude=&vehicleType=&query=` | — | `GetNearbyFacilitiesResponse` (distance + available/occupancy/price per type; blank `query` = nearest within `Nearby:NearMeRadiusKm`, `query` = name/address search anywhere, best match first then nearest, max 50; `available` = occupancy − bookings overlapping the pin's `[now, now+1h)`; includes `isFree` markers for public free parkings) | Bearer token |
| POST | `/facilities` | `CreateParkingFacilityRequest` | `Guid` (facility id) | Bearer token |
| GET | `/facilities` | — | `GetParkingFacilitiesResponse` (user, with available/occupancy + pending flag) | Bearer token |
| GET | `/facilities/{facilityId}` | — | `GetParkingFacilityByIdResponse` (available/occupancy + pending set, no spot list) | Bearer token |
| GET | `/facilities/{facilityId}/detail?vehicleType=` | — | `GetPublicFacilityDetailResponse` (rider "View details": name, description, address, gallery, rating, per-type `occupancy`/`available`/`pricePerHourNpr`; Verified-only and 404 for a lot serving no space of `vehicleType`; reviews come from `/reviews`) | Bearer token |
| GET | `/facilities/{facilityId}/availability?vehicleType=&date=&fromUtc=&toUtc=` | — | `GetFacilityAvailabilityResponse` (hourly Kathmandu slots with `fromUtc/toUtc`, `fromLocal/toLocal`, `capacity`, `available`, `isBooked`; `date` = a local day — today starts at the next local hour — or `fromUtc`/`toUtc` for one exact window; 409 for a non-Verified lot or one with no space of that type) | Bearer token |
| PUT | `/facilities/{facilityId}/capacity` | `UpdateFacilityCapacityRequest` | `Unit` (`{}`; Verified lots stage to pending) | Bearer token |
| POST | `/facilities/{facilityId}/images` | multipart `files` | `{ Images[] }` | Bearer token |
| POST | `/facilities/{facilityId}/reviews` | `CreateParkingFacilityReviewRequest` | `Guid` (review id) | Bearer token |
| GET | `/facilities/{facilityId}/reviews` | — | `GetParkingFacilityReviewsResponse` | Bearer token |
| GET | `/free-parkings/{freeParkingId}` | — | `GetPublicFreeParkingResponse` (marker detail; active, non-deleted only) | Bearer token |
| POST | `/profile/picture` | multipart `file` | `{ ProfileImageUrl }` | Bearer token |
| POST | `/backoffice/auth/login` | `BackOfficeLoginRequest` | `BackOfficeLoginResponse` | No |
| GET | `/backoffice/riders` | `(?vehicleType=)` | `GetRidersResponse` | BackOffice bearer |
| GET | `/backoffice/organizations` | `(?approvalStatus=)` | `GetOrganizationsResponse` (BackOffice) | BackOffice bearer |
| GET | `/backoffice/parking-providers` | — | `GetParkingProvidersResponse` (BackOffice oversight list, no approval) | BackOffice bearer |
| GET | `/backoffice/facilities` | `(?approvalStatus=)` | `GetParkingFacilitiesResponse` (BackOffice) | BackOffice bearer |
| GET | `/backoffice/facilities/{facilityId}` | — | `GetParkingFacilityDetailResponse` | BackOffice bearer |
| GET | `/backoffice/licenses` | `(?approvalStatus=)` | `GetLicensesResponse` (license queue with rider contact) | BackOffice bearer |
| PUT | `/backoffice/organizations/{id}/approval` | `UpdateOrganizationApprovalRequest` | `Unit` (`{}`; re-fetch list) | BackOffice bearer |
| PUT | `/backoffice/facilities/{id}/approval` | `UpdateParkingFacilityApprovalRequest` | `Unit` (`{}`; re-fetch list) | BackOffice bearer |
| PUT | `/backoffice/facilities/{id}/capacity-approval` | `UpdateFacilityCapacityApprovalRequest` | `Unit` (`{}`; re-fetch detail) | BackOffice bearer |
| PUT | `/backoffice/licenses/{id}/approval` | `UpdateDrivingLicenseApprovalRequest` | `Unit` (`{}`; re-fetch list) | BackOffice bearer |
| GET | `/backoffice/free-parkings` | `(?name=&isActive=)` | `GetFreeParkingsResponse` (all non-deleted, ordered by name; optional `name` partial + `isActive=true/false`) | BackOffice bearer |
| POST | `/backoffice/free-parkings` | multipart `name, description, address, latitude, longitude, twoWheelerOccupancy, fourWheelerOccupancy, isActive, files` | `Guid` (free parking id) | BackOffice bearer |
| GET | `/backoffice/free-parkings/{id}` | — | `GetFreeParkingByIdResponse` (active or inactive; deleted → 404; full images) | BackOffice bearer |
| PUT | `/backoffice/free-parkings/{id}` | multipart `name, description, address, latitude, longitude, twoWheelerOccupancy, fourWheelerOccupancy, isActive, keepImageIds, files` | `Unit` (`{}`; re-fetch detail) | BackOffice bearer |
| DELETE | `/backoffice/free-parkings/{id}` | — | `Unit` (`{}`; soft delete) | BackOffice bearer |
| POST | `/gate/entry-exit` | `ScanGateCommand` (passToken, facilityId) | `ScanGateResponse` (direction, outcome, gate timestamps, overstay snapshot) | Bearer token |
| GET | `/bookings/init?facilityId=` | — | `GetBookingInitResponse` (parking name + per-type occupancy + the rider's vehicles that this lot can take for the "Book a spot" screen; Verified-only, 404 otherwise) | Bearer token |
| GET | `/bookings/{bookingId}/exit-summary` | — | exit + overstay summary (local times, NPR amounts) | Bearer token |
| GET | `/bookings/{bookingId}/overstay/summary` | — | overstay summary (minutes, grace, billable hours, rate, amount) | Bearer token |
| GET | `/bookings/{bookingId}/transactions` | — | prepaid + overstay payments merged | Bearer token |
| POST | `/payments/overstay` | `CreateOverstayPaymentRequest` | gateway mode/payload (overstay charge) | Bearer token |
| GET | `/payments/khalti/overstay/return` | `?pidx&status&amount` | overstay reconciliation result | No (AllowAnonymous) |
| POST | `/walkins` | `CreateWalkInBookingCommand` (facilityId, vehicleType, hours, riderName, phoneNumber, plateNumber) | `CreateWalkInBookingResponse` (PendingPayment hold + snapshot + amount) | Bearer token (facility staff) |
| GET | `/walkins?facilityId=&status=` | — | `GetWalkInsResponse` (staff board, newest first; `status` = BookingStatusEnum number) | Bearer token (facility staff) |
| GET | `/walkins/lookup?facilityId=&phone=` | — | `FindWalkInByPhoneResponse` (today's Active walk-ins at the facility under the normalised phone, full creation snapshot; picker). Exit without a scan via `/walkins/{id}/exit` | Bearer token (facility staff) |
| GET | `/walkins/{bookingId}/pass` | — | `GetBookingPassResponse` (the same signed pass an app rider gets) | Bearer token (facility staff) |
| POST | `/walkins/{bookingId}/pay` | `CreateWalkInPaymentCommand` (facilityId, gateway) | `CreatePaymentResponse` (gateway pay-URL = dynamic QR) | Bearer token (facility staff) |
| POST | `/walkins/{bookingId}/verify-payment` | `VerifyWalkInPaymentCommand` (facilityId) | `VerifyWalkInPaymentResponse` (manual settlement + booking state) | Bearer token (facility staff) |
| POST | `/walkins/{bookingId}/exit` | `CompleteWalkInExitCommand` (facilityId) | `CompleteWalkInExitResponse` (exit + overstay snapshot) | Bearer token (facility staff) |
| POST | `/walkins/{bookingId}/overstay-pay` | `CreateWalkInOverstayPaymentCommand` (facilityId, gateway) | `CreateOverstayPaymentResponse` (dynamic QR) | Bearer token (facility staff) |
| POST | `/walkins/{bookingId}/verify-overstay` | `VerifyWalkInOverstayPaymentCommand` (facilityId) | `VerifyWalkInOverstayPaymentResponse` | Bearer token (facility staff) |

Note: BackOffice list endpoints use the **`BackOfficeOnly`** authorization policy (`Role = BackOffice` claim) — app-user tokens are rejected. BackOffice routes are `/backoffice/*` (no `/api` prefix); organization, parking-provider, facility and free-parking routes are top-level (`/organizations`, `/parking-providers`, `/facilities`, `/free-parkings`) using app-user Bearer tokens.

**Commands** (built from the request body via `FromRequest`):
```
SendOtpCommand      (PhoneNumber)                                              -> SendOtpResponse     (Message, ExpiresAt, DevCode)
VerifyOtpCommand    (PhoneNumber, Code)                                       -> VerifyOtpResponse  (UserId, AccessToken, RefreshToken, AccessTokenExpiresAt, IsNewUser, IsProfileComplete)
RefreshTokenCommand (RefreshToken)                                            -> RefreshTokenResponse (UserId, AccessToken, RefreshToken, AccessTokenExpiresAt, IsProfileComplete)
LogoutCommand       (RefreshToken)                                            -> LogoutResponse     (Message)
UpdateProfileCommand(FullName, PhoneNumber, Email, Gender, DateOfBirth)            -> Guid (user id; Gender is GenderEnum, DateOfBirth is DateOnly "yyyy-MM-dd")
CreateVehicleCommand(VehicleTypeEnum, VehicleCategoryEnum, Name, VehicleNumber, Brand, Model, Color) -> Guid (vehicle id; VehicleCategory must agree with VehicleType; Verified license with insufficient categories → 409)
CreateDrivingLicenseCommand(LicenseNumber, CategoriesRaw "2,4", ExpiryDateRaw yyyy-MM-dd, Front/Back file uploads) -> Guid (license id; parsing + S3 upload + resubmission-after-Rejected all in the handler; API tier only maps the multipart form)
CreateOrganizationCommand (Name, RegistrationNumber, ContactNumber, Address)   -> Guid (organization id)
CreateParkingProviderCommand (ProviderType, OrganizationId?)                   -> Guid (provider id)
CreateParkingFacilityCommand (ProviderId, Name, Description?, Address, Latitude?, Longitude?, HasMarkedParkingLot, TwoWheelerOccupancy, FourWheelerOccupancy, LandAreaSqM?) -> Guid (facility id)
UpdateFacilityCapacityCommand (FacilityId, TwoWheelerOccupancy?, FourWheelerOccupancy?, LandAreaSqM?) -> Unit (Verified → pending columns; else live)
UploadImages (multipart files, owner-only, S3)                               -> { Images[Id, Url, FileName, ContentType, SizeInBytes, SortOrder] }
UploadProfilePicture (multipart file, replaces previous)                        -> { ProfileImageUrl }
CreateParkingFacilityReviewCommand (FacilityId, Rating 1-5, Comment?)           -> Guid (review id) — requires Verified facility (booking check: TODO)
```

**Queries** (`GET`, no body):
```
GetProfileQuery     ()                                                        -> GetProfileResponse (FullName, PhoneNumber, Email, Gender, GenderDescription, DateOfBirth?, MemberSince, IsProfileComplete, HasVehicle, BookingsCount, AmountSavedInNpr, Rating)
GetVehiclesQuery    ()                                                        -> GetVehiclesResponse (Vehicles[Id, VehicleType, VehicleTypeDescription, VehicleCategory, VehicleCategoryDescription, Name, VehicleNumber, Brand, Model, Color], HasVehicle)
GetDrivingLicenseQuery ()                                                     -> DrivingLicenseResponse (Id, LicenseNumber, Categories[], CategoryDescriptions[], FrontImageUrl, BackImageUrl, ExpiryDate, ApprovalStatus, ApprovalStatusDescription; 404 when nothing submitted)
GetOrganizationsQuery () [user]                                                  -> GetOrganizationsResponse (Organizations[Id, Name, RegistrationNumber, ContactNumber, Address, ApprovalStatus, ApprovalStatusDescription, Role, RoleDescription])
GetParkingProvidersQuery () [user]                                               -> GetParkingProvidersResponse (ParkingProviders[Id, ProviderType, ProviderTypeDescription, OwnerUserId, OwnerOrganizationId])
GetParkingFacilitiesQuery () [user]                                              -> GetParkingFacilitiesResponse (Facilities[Id, ..., Available×2, Occupancy×2, LandAreaSqM, Prices×2, HasPendingCapacityChange, ...])
GetParkingFacilityByIdQuery (FacilityId)                                      -> GetParkingFacilityByIdResponse (Facility[...] + Available×2 + Images + pending set, no spot list)
GetNearbyFacilitiesQuery (Latitude, Longitude, VehicleType?, Query?) -> GetNearbyFacilitiesResponse (Facilities[..., TwoWheeler{Available,Occupancy,Price}, FourWheeler{...}, IsFree] max 50; blank Query = Verified + free lots within Nearby:NearMeRadiusKm (default 1 km) nearest first; Query = case/space-insensitive name+address search of Verified + free lots with no distance filter, ordered name-prefix → name-contains → address-only, then nearest; available = occupancy − live bookings whose window overlaps [now, now+1h), plus unexpired holds; IsFree markers are Parkwo's free parkings with price 0)
GetFacilityAvailabilityQuery (FacilityId, VehicleType, Date?, FromUtc?, ToUtc?) -> GetFacilityAvailabilityResponse (FacilityId, FacilityName, Date?, VehicleType, VehicleTypeDescription, Capacity, Slots[FromUtc, ToUtc, FromLocal, ToLocal, Available, IsBooked]; a local day of hourly slots — today from the next local hour — or one exact window via FromUtc/ToUtc; IsBooked = Available == 0; 404 unknown, 409 non-Verified or no space of that type)
GetBookingInitQuery (FacilityId)                                            -> GetBookingInitResponse (FacilityId, FacilityName, TwoWheelerOccupancy, FourWheelerOccupancy, Vehicles[Id, VehicleType, ..., Color] filtered to the types the lot serves, HasVehicle; the "Book a spot" screen; Verified-only, 404 otherwise)
GetPublicFacilityDetailQuery (FacilityId, VehicleType?)                       -> GetPublicFacilityDetailResponse (Id, Name, Description, Address, Lat/Long, HasMarkedParkingLot, AverageRating, RatingCount, Images[], TwoWheeler{Occupancy,Available,PricePerHourNpr}, FourWheeler{...}; the rider "View details" screen — Verified-only, and 404 when VehicleType is set but the lot serves none of it; PricePerHourNpr null for a type not offered; available = pin window [now, now+1h))
GetParkingFacilityReviewsQuery (FacilityId)                                   -> GetParkingFacilityReviewsResponse (FacilityId, AverageRating, RatingCount, Reviews[Id, Rating, Comment, AuthorId, AuthorFullName, CreatedAtUtc] newest-first)
GetPublicFreeParkingQuery (FreeParkingFacilityId)                            -> GetPublicFreeParkingResponse (Id, Name, Description, Address, Latitude, Longitude, Occupancy×2, Images[]; active + non-deleted only, else 404)
GetRidersQuery      (VehicleType?)                                             -> GetRidersResponse (Users[Id, FullName, PhoneNumber, IsProfileComplete, Vehicles])
GetOrganizationsQuery (ApprovalStatus?) [BackOffice]                              -> GetOrganizationsResponse (Organizations[Id, Name, RegistrationNumber, ContactNumber, Address, ApprovalStatus, ApprovalStatusDescription])
GetParkingProvidersQuery () [BackOffice]                                              -> GetParkingProvidersResponse (ParkingProviders[Id, ProviderType, ProviderTypeDescription, Owner...] — oversight list, no approval)
GetParkingFacilitiesQuery (ApprovalStatus?) [BackOffice]                          -> GetParkingFacilitiesResponse (Facilities[Id, ..., Occupancy×2, LandAreaSqM, Prices×2, HasPendingCapacityChange, ...])
GetParkingFacilityDetailQuery (FacilityId)                                     -> GetParkingFacilityDetailResponse (Facility[...] + Images + pending set + estimatedAreaRequiredSqM/exceedsLandArea)
GetFreeParkingsQuery (Name?, IsActive?) [BackOffice]                          -> GetFreeParkingsResponse (FreeParkings[Id, Name, Description, Address, Lat/Long, Occupancy×2, IsActive, CreatedAtUtc, UpdatedAtUtc, ImageCount, FirstImageUrl]; all non-deleted ordered by name; `Name` case-insensitive partial, `IsActive` optional)
GetFreeParkingByIdQuery (FreeParkingFacilityId) [BackOffice]                  -> GetFreeParkingByIdResponse (active or inactive, full Images[]; deleted → 404)
```

**BackOffice commands** (Password-based auth — no OTP):
```
BackOfficeLoginCommand (UserNameOrEmail, Password)                             -> BackOfficeLoginResponse (AccessToken, AccessTokenExpiresAt, FullName, UserName, Email)
UpdateOrganizationApprovalCommand (OrganizationId, ApprovalStatus, RejectionReason?) -> Unit (transition-matrix enforced; reason required on Rejected)
UpdateParkingFacilityApprovalCommand (FacilityId, ApprovalStatus, RejectionReason?) -> Unit
UpdateFacilityCapacityApprovalCommand (FacilityId, Approve, RejectionReason?) -> Unit (approve flips pending live; reject clears with reason)
UpdateDrivingLicenseApprovalCommand (LicenseId, ApprovalStatus, RejectionReason?) -> Unit
CreateFreeParkingCommand (Name, Description?, Address, Latitude, Longitude, TwoWheelerOccupancy?, FourWheelerOccupancy?, IsActive, Images[]) -> Guid (free parking id; one multipart request — fields + photos; goes live with no approval)
UpdateFreeParkingCommand (FreeParkingFacilityId, Name, Description?, Address, Latitude, Longitude, TwoWheelerOccupancy?, FourWheelerOccupancy?, IsActive, KeepImageIds[], NewImages[]) -> Unit (one multipart request — final image state)
DeleteFreeParkingCommand (FreeParkingFacilityId)                              -> Unit (soft delete; also flips IsActive off)
```

**Walk-in commands** (staff device — app-user Bearer token, facility-scoped; every handler re-checks `GateAccess`):
```
CreateWalkInBookingCommand (FacilityId, VehicleType, Hours 1-24, RiderName, PhoneNumber, PlateNumber)        -> CreateWalkInBookingResponse (unpaid hold; snapshotted Parkwo rate; null owner + rider snapshots)
CreateWalkInPaymentCommand (BookingId, FacilityId, Gateway)                 -> CreatePaymentResponse (prepaid gateway pay-URL = dynamic QR; Payment.UserId null)
VerifyWalkInPaymentCommand (BookingId, FacilityId)                          -> VerifyWalkInPaymentResponse (settles the latest attempt + confirms booking; idempotent)
GetWalkInPassQuery (BookingId)                                             -> GetBookingPassResponse (the same pass as an app rider)
GetWalkInsQuery (FacilityId, Status?)                                      -> GetWalkInsResponse (staff board; newest first)
FindWalkInByPhoneQuery (FacilityId, PhoneNumber)                           -> FindWalkInByPhoneResponse (today's Active matches at the facility; full creation snapshot; phone normalised both sides)
CompleteWalkInExitCommand (BookingId, FacilityId)                          -> CompleteWalkInExitResponse (Complete + overstay snapshot in one transaction)
CreateWalkInOverstayPaymentCommand (BookingId, FacilityId, Gateway)       -> CreateOverstayPaymentResponse (post-exit overstay QR; OverstayPayment.UserId null)
VerifyWalkInOverstayPaymentCommand (BookingId, FacilityId)                 -> VerifyWalkInOverstayPaymentResponse (manual overstay settlement)
```

### 7. OTP Sender

`IOtpSender` interface (`ParkingApp.Application/Common/Interfaces/IOtpSender.cs`, namespaced `ParkingApp.Application.Auth.Interfaces`) with a single method:
- `SendAsync(phoneNumber, code, cancellationToken)`

Development implementation (`ParkingApp.Infrastructure/Auth/ConsoleOtpSender.cs`) logs OTP to console. Production implementation (`ParkingApp.Infrastructure/Sms/NestSmsOtpSender.cs`) posts to `POST https://auth.nestsms.com/api/v1/sms/send` with `X-API-Key`, `template_id`, `message_type: otp` and the `otp` / `app_name` variables. The key and template are read from `Sms:NestSms`; no config flag can enable paid delivery — only `IHostEnvironment.IsProduction()` can. OTP send failures cancel the stored code and return 502 so the user can retry.

### 8. Result Pattern

`Result<T>` (`ParkingApp.Application/Common/Result.cs`) wraps all service responses:
- `Result<T>.Success(value)` -- Returns data with 200
- `Result<T>.Failure(error, statusCode)` -- Returns error with status code

### 9. Docker Compose

Services provisioned:
- **PostgreSQL 17 + PostGIS 3.5** -- `localhost:5432`
- **Redis 7** -- `localhost:6379` (not yet wired)

## Secrets

No password, key, token or connection string is ever kept in `appsettings*.json` — those files are committed. Every secret comes from outside the repo:

| Where | Source |
|---|---|
| Local development | .NET **user secrets** (stored in your user profile, never in the repo). The API and `ParkingApp.Job` share one store (`UserSecretsId` `parkwo-dev-secrets`), so you set them once. |
| docker-compose | `.env` (git-ignored; copy `.env.example`). Compose refuses to start when a required value is missing. |
| Render / AWS | Environment variables, `Section__Key` (e.g. `Jwt__Secret`). On AWS, inject them from Secrets Manager / Parameter Store into the EC2 service environment. |

**Required** (the API and the job refuse to start without them, naming the missing key): `ConnectionStrings:DefaultConnection`, `Jwt:Secret` (≥ 32 chars), `S3:Endpoint`, `S3:AccessKey`, `S3:SecretKey`.
**Optional** (the feature stays off until set): `Pass:SigningKey`, `Khalti:SecretKey` / `Khalti:PublicKey`, `Email:ApiKey`, `Email:UserName` / `Email:Password`.

First-time local setup (PowerShell, from the repo root):

```powershell
Copy-Item secrets.template.json secrets.json   # secrets.json is git-ignored
# edit secrets.json and fill in the values, then:
Get-Content secrets.json | dotnet user-secrets set --project ParkingApp
dotnet user-secrets list --project ParkingApp  # check
Remove-Item secrets.json                        # optional: the values now live in user secrets
```

Rotate anything that was ever committed: earlier versions of `ParkingApp/appsettings.Development.json` contained a real database password, and it stays in git history.

## Running Locally

```bash
# Start database (needs .env — copy .env.example)
docker-compose up -d postgres

# Apply migrations (needs the user secrets above)
dotnet ef database update --project ParkingApp.Infrastructure --startup-project ParkingApp

# Run API
dotnet run --project ParkingApp

# Run background jobs (birthday emails, withdrawal processing)
dotnet run --project ParkingApp.Job
```

## Owner withdrawals

Riders pay Parkwo's merchant account; owners withdraw their share on request.

1. **Registration** — the owner picks `payoutFrequency` (Weekly or Monthly) and gives a payout bank account. BackOffice verifies the account (`PUT /backoffice/parking-providers/{id}/payout-account/verify`); any later change of account un-verifies it.
2. **Revenue page** — `GET /parking-providers/{id}/earnings` returns the withdrawable balance (earnings up to the last closed week — Sunday to Saturday, Kathmandu — or calendar month, after `Payouts:HoldingDays`), its breakdown (booking revenue − platform fee + overstay), the transfer fee, the net payout, earnings still pending, and `canWithdraw` / `cannotWithdrawReason` for the button.
3. **Withdraw button** — `POST /parking-providers/{id}/withdrawals` saves a `WithdrawalRequests` row (status **Requested**) for the whole withdrawable balance. The server computes the amount and snapshots the bank account. While a request is open the button is disabled (`canWithdraw: false`), and a unique index allows only one open request per provider. The owner can cancel while it is still Requested.
4. **BackOffice review** — `GET /backoffice/withdrawals?status=1` is the queue. The detail view recomputes the window's earnings (`amountMatches`) and shows the full account. **Approve** needs a verified, unchanged account and a matching amount; otherwise **Reject** with a reason (earnings return to the owner's balance).
5. **Hourly job** (`ParkingApp.Job`) — every **Approved** request → **Processing** → handed to the bank → **SentToBank**, or **Failed** if refused. Today the bank step is a manual queue (`ManualBankTransferGateway`): finance transfers in the bank portal.
6. **Confirmation** — BackOffice marks **Paid** (with the bank reference) or **Failed**. The job emails the owner a receipt for every Paid request.

```
Requested ─► Approved ─► Processing ─► SentToBank ─► Paid
   │  └► Rejected (BO)       (job)        (job)  └─► Failed
   └► Cancelled (owner)
```

Settings (`Payouts:*`, defaults): `HoldingDays` 3, `MinimumWithdrawalNpr` 500, `TransferFeeNpr` 10 (deducted from the owner's earnings and shown on the receipt). Job: `Jobs:WithdrawalProcessing:IntervalMinutes` 60.

## Push notifications

Firebase Cloud Messaging, for the rider app (riders and owners) and the staff app.

```
API request (e.g. Khalti callback) ──► same SaveChanges ──► domain rows + Notifications rows (Pending)
                                                                        │
ParkingApp.Job · CampaignDispatchJob (every 30 s) ─► fans out BackOffice campaigns to Notifications rows
                                                                        │
ParkingApp.Job · NotificationDispatchJob (every 5 s) ◄─────────────────┘
   claims Pending rows ─► looks up PushDevices ─► FCM ─► Sent / NoDevices / retry (max 3) ─► Failed
   campaign rows are grouped by CampaignId and multicast together; tokens FCM reports dead are deleted

```

- **Apps register their token.** After login and on every FCM token refresh: `POST /devices` (rider) or `POST /staff/devices` (staff) with `{ token, platform, deviceName }` (`platform` 1 Android, 2 iOS, 3 Web). On logout send `deviceToken` in the logout body (or call `POST /devices/unregister`).
- **Inbox.** `GET /notifications?unreadOnly=&page=` (and `/staff/notifications`) returns the list plus `unreadCount`. `PUT /notifications/{id}/read`, `PUT /notifications/read-all`. Every push's data carries `type` (`NotificationTypeEnum`) and the ids to deep-link (`bookingId`, `facilityId`, `withdrawalId`, …); ordinary pushes also carry `notificationId`, while campaign pushes carry `campaignId` instead.
- **Why a queue, not a direct send.** The notification row is written in the same transaction as the change it announces, so a rolled-back booking never announces itself, a request never waits on Firebase, and a push that fails still shows in the inbox.

| When | Rider | Gate staff (that facility) | Owner |
|---|---|---|---|
| Payment confirmed (Khalti callback) | Booking confirmed | **New booking** — vehicle, plate, window | |
| Hold lapses unpaid | Booking expired | | |
| 15 min before start (reminder job) | Starts soon | **Rider arriving** — name, plate, time | |
| Entry scan | Checked in | | |
| 15 / 10 / 5 min before end (reminder job) | Time almost up ×3 | | |
| End of paid window (reminder job) | Time ended — overstay charged after grace | | |
| Exit scan | Checked out, or **Overstay charge due** | | |
| Overstay paid | Overstay receipt | | |
| Rider cancels a paid booking | | Booking cancelled | |
| Organization / provider / facility / license submitted | Submitted, under review (to the owner only) | | ✓ |
| License reviewed | Verified / rejected + reason | | |
| Organization / facility / capacity reviewed | | | Verified / rejected + reason |
| Withdrawal requested / cancelled; payout account verified; withdrawal approved / rejected / sent / paid / failed | | | ✓ |
| New review on a facility | | | ✓ |
| Birthday | ✓ | | |
| BackOffice campaign | ✓ | ✓ | ✓ |

Walk-in riders have no account, so they get no push. Staff opening a walk-in are already at the gate. Only the individual or organization **owner** receives owner-facing pushes; organization members do not.

**BackOffice broadcasts.** `/backoffice/notifications/campaigns` creates, lists, inspects, sends now and cancels campaigns. Audiences: `AllUsers`, `Providers` (owners only), `GateStaff`, `FacilityStaff` (by facility ids), `SelectedUsers`, `SelectedStaff`; `/backoffice/notifications/campaigns/audience-options` supplies the picker. `ScheduledAtUtc` is nullable: no value means immediate; a future value is sent by the campaign job. Campaign rows are multicast in one Firebase call per group of up to 500 devices, with each inbox row marked from its own device's result.

**Setup.** Firebase console → Project settings → Service accounts → *Generate new private key*. Keep the file out of the repo (it is gitignored) and give it to the **job** process: `Firebase:CredentialsPath` (compose: `FIREBASE_KEY_FILE` = host path, `FIREBASE_CREDENTIALS_PATH=/run/secrets/firebase.json`) or `Firebase:CredentialsJson` (the file's content). Without either, pushes are only logged. Settings: `Jobs:NotificationDispatch:IntervalSeconds` 5, `Jobs:CampaignDispatch:IntervalSeconds` 30, `Jobs:CampaignDispatch:StaleAfterMinutes` 10, `Jobs:BookingReminders:ArrivalLeadMinutes` 15, `Jobs:BookingReminders:EndingLeadMinutes` 15/10/5.

## Test Server (all-in-one: API + Postgres)

```bash
# From the repo root (Docker Desktop must be running)
docker compose up -d --build

# Follow the API logs (migrations apply automatically at startup)
docker compose logs -f api
```

- API: `http://localhost:8080` (OpenAPI JSON at `/openapi/v1.json` in Development)
- Interactive API docs (Swagger UI, try-it included): `http://localhost:8080/swagger` — the mobile team pastes the `accessToken` from login into **Authorize** once and every request then carries it
- Files: the S3 bucket from `S3_ENDPOINT` / `S3_ACCESS_KEY` / `S3_SECRET_KEY` / `S3_BUCKET` in `.env`.
- Logs: Serilog ships API logs to Elasticsearch (index `parkingapp-logs-YYYY.MM`); view/search in Kibana at `http://localhost:5601`. Console logging stays as fallback when ES is unreachable.
- The `api` service waits for postgres (healthcheck) and applies pending EF migrations on boot, so no manual `database update` is needed. The bucket is never created by the app; it must exist.
- Phones open files through presigned S3 links returned by the API.
- Tear down: `docker compose down` (add `-v` to also wipe the database).

## Hosting the Integration Server (for the mobile team)

Any Linux VPS with Docker works (2 vCPU / 4 GB RAM is plenty for integration).

```bash
# 1. On the server: install Docker, open ports 22/80/443
# 2. Point DNS A records at the server: api.<domain>
# 3. Clone + configure:
git clone git@github.com:Prabiin/Parkwo.git && cd Parkwo
cp .env.example .env && nano .env   # fill domains + secrets
# 4. Launch:
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
```

- API: `https://api.<domain>` — Swagger UI docs at `https://api.<domain>/swagger`
- Images are served straight from S3 through short-lived presigned links in API responses
- Caddy terminates TLS automatically (Let's Encrypt) — required, since mobile OSes reject plain-HTTP APIs.
- This sandbox intentionally runs `ASPNETCORE_ENVIRONMENT=Development` (Swagger UI + DevCode OTP visible) so the team can integrate without buying SMS. It is **not** a production posture: rotate all secrets and set `Sms:NestSms:ApiKey` (live key) plus `Sms:NestSms:TemplateId` before any public launch.

## Testing Auth

Use the `ParkingApp.http` file or Postman:

1. **Request OTP**: `POST /api/auth/send-otp` with just the phone number (+ optional `channel`). The code is returned as `DevCode` in the response (dev stand-in for SMS).
2. **Verify**: `POST /api/auth/verify-otp` with phone + code. Check `isNewUser` / `isProfileComplete` — a phone-only account is auto-created on first use.
3. **Onboard**: if `isNewUser` (or `!isProfileComplete`), the app routes to the user form: phone number auto-populated from the OTP step and locked, user fills full name, email, gender and date of birth (all mandatory) → `PUT /profile` with all five fields. `IsProfileComplete` = name + email + gender + DOB present (picture stays optional).
4. **Add vehicle from the app**: from the Vehicles tab, `POST /api/vehicles` with vehicle type + number plate (Bearer token). Vehicle-dependent actions prompt "Add vehicle first" until at least one plate exists.
5. **Use the access token** in `Authorization: Bearer <token>` header
6. **Refresh**: `POST /api/auth/refresh-token` when access token expires (returns `isProfileComplete` so unfinished onboarding is re-queued)

**BackOffice** (admin console):
1. **Login**: `POST /backoffice/auth/login` with `SuperAdmin` + `P@ssw0rd` -> returns a BackOffice bearer token.
2. **List pending work**: `GET /backoffice/organizations?approvalStatus=Pending`, `GET /backoffice/facilities?approvalStatus=Pending`, `GET /backoffice/licenses?approvalStatus=Pending`, `GET /backoffice/riders`, `GET /backoffice/parking-providers` (oversight, no approval) (all require the BackOffice token).
3. **Verify a facility**: `GET /backoffice/facilities/{id}` — the two/four-wheeler occupancy claims, area, uploaded images and ratings. No images → slower manual review.
4. **List a public free parking**: `POST /backoffice/free-parkings` — a single multipart request with the fields (name, description, address, lat/long, optional occupancy + `isActive`) **and** the picked images under `files`. These are Parkwo's own listings — no provider, no approval, never bookable — and appear on the rider map as `isFree` markers. **Edit** the same way: load the form from `GET /backoffice/free-parkings/{id}` (fields + images), then `PUT /backoffice/free-parkings/{id}` as one multipart request where `keepImageIds` lists the existing photo ids to retain, `files` adds new ones, and any existing photo not kept is deleted. Manage the list with `GET /backoffice/free-parkings` (all non-deleted, ordered by name; `?name=&isActive=` narrows by partial name and Active/Inactive) and soft-delete via `DELETE` (deleted rows disappear everywhere).

**Provider catalog flow** (supply side):
1. Become a provider: `POST /parking-providers` (`Individual`, or `Company` + owned `organizationId`).
2. `POST /facilities` under your provider with occupancy, then optionally `POST /facilities/{id}/images` (multipart) — more evidence, faster compliance review. You never set a price: Parkwo's rate (`ParkwoPricing`) applies marketplace-wide. Later capacity increases via `PUT /facilities/{id}/capacity` (Verified lots stage to pending).
3. Optionally `POST /facilities/{id}/images` (multipart) — more evidence, faster compliance review.
4. `GET /facilities` shows your inventory with spot counts, image counts, ratings and `ApprovalStatus`; compliance sees the same via BackOffice.
5. Riders review once the facility is `Verified`: `POST /facilities/{id}/reviews` (one per rider; a completed-booking gate follows with bookings).

**Walk-in desk flow** (staff device, app-user token for a provider owner / org Monitor-Admin-Owner; every call is facility-scoped):
1. Open a hold: `POST /walkins` `{ facilityId, vehicleType: 1, hours: 2, riderName: "Ram Bahadur", phoneNumber: "9800000000", plateNumber: "BA 3 JA 1234" }` → a `PendingPayment` booking with the snapshotted amount. No account is created.
2. Take payment: `POST /walkins/{bookingId}/pay` `{ facilityId, gateway: 1 }` → `payload` is the gateway pay-URL; render it as a QR for the rider to scan. If the callback lags: `POST /walkins/{bookingId}/verify-payment` `{ facilityId }` — this records who confirmed, admits the vehicle, and fixes the entry timestamp the stay is measured from. There is no separate entry scan.
3. Issue the exit pass, **after** step 2: `GET /walkins/{bookingId}/pass` → `passToken`; show it to the rider to photograph and keep for the way out. It is refused while the booking is merely `Confirmed`, because entry has not been recorded yet.
4. Exit without a readable QR: `GET /walkins/lookup?facilityId=<id>&phone=9800000000` → returns today's Active walk-in(s) at that facility under the number, each with the full creation snapshot. Match the `plateNumber` against the vehicle, then `POST /walkins/{bookingId}/exit` `{ facilityId }`; the response carries the overstay snapshot. No scan needed.
5. Settle an overstay: `POST /walkins/{bookingId}/overstay-pay` `{ facilityId, gateway: 1 }` for the QR, then `POST /walkins/{bookingId}/verify-overstay` `{ facilityId }` if the callback lags.
6. Staff board: `GET /walkins?facilityId=<id>` (all), `?status=1` (unpaid holds), `?status=3` (still parked).

## Branching & Environments

- `main` — frozen release line. Do not commit here directly.
- `release/dev` — integration branch. All work lands here via PR.
- `feature/<what>` — checked out from `release/dev`, e.g. `feature/facility-search`. Commit + push the branch, open a PR against `release/dev`.
- Merging into `release/dev` triggers the `release-dev` workflow: `dotnet test`, then builds the API image and pushes `ghcr.io/prabiin/parkwo:dev` (+ `dev-<sha>`) to GitHub Container Registry. The hosted dev env pulls `:dev`.
- Later: `release/sit`, `release/uat` branches with their own workflows once development completes.

## Roadmap (Plans — focus on ONE item at a time)

### Backlog (TODO)

- [ ] **Country flag + dial code init API** — for the first screen of the auth page: an init API that returns the country list with its flag and dial code for the phone-number picker.
- [ ] **BackOffice role page actions + menu seeding** — implement role-based page actions and seed the BackOffice navigation menus.

### Phase 0 — Release what works today (unblocks the mobile team)

- [ ] **Set up Git + GitHub** — repo is not under version control yet; two GitHub accounts on this machine (office + personal) → set up SSH keys + `~/.ssh/config`, `git init`, add `.gitignore`, push to GitHub (Render deploys from GitHub).
- [ ] **Free Postgres with PostGIS** (hosted DB has no 30-day expiry) — Supabase or Neon free tier; Project connection string once created.
- [ ] **Apply migrations to hosted DB** — `dotnet ef database update` against the hosted connection string.
- [ ] **Deploy API to Render** (free web service) — env vars via `ConnectionStrings__DefaultConnection`, `Jwt__Secret`, `Jwt__Issuer`, `Jwt__Audience`; confirm app listens on Render's `PORT`. For staff email use **`Email__Provider=Resend`** with `Email__ApiKey`, `Email__From` (an address on a domain verified in the Resend account via SPF/DKIM — not a `gmail.com` address) and `Email__ReplyTo` (a real inbox, since the sender is `noreply@`); **do not set `Email__Host`**, because SMTP cannot work here — Render blocks outbound 25/465/587 on every plan, and a leftover `Email__Host` would select the SMTP path and hang for the timeout. With no `Email__Provider` set, generated passwords go to the Render log stream instead of an inbox (and that stream must then be treated as burned). `Otp__ExposeDevCode` stays off outside Development on purpose.
- [ ] **Keep-alive monitor** — free UptimeRobot ping every ~10 min (avoids the 15-min idle + cold-start lag for the mobile team).
- [ ] Global error handling middleware
- [ ] Production JWT secret management (env var, never committed)
- [ ] Confirm base URL + auth flow with the mobile team's APK

### Phase 1 — Auth & profile

- [ ] User profile endpoints (get / update profile)
- [x] Real SMS OTP sender (NestSMS HTTPS API behind `IOtpSender`, Production only). Email delivery itself is done — `ResendEmailSender` on Render, `SmtpEmailSender` elsewhere, see Hat 5.
- [ ] Rate limiting (OTP resend/verify abuse)

### Phase 2 — Parking spaces (landlord)

- [ ] Domain models: `ParkingSpace`, `ParkingZone`
- [ ] Landlord CRUD API (`Commands/Create|Update|Delete/` + `Queries/` pattern)
- [ ] Accept `lat`/`long` from mobile (map stays client-side)
- [ ] Photo/video upload via S3 presigned URLs
- [ ] Spot QR generation (entry/exit scan)

### Phase 3 — Search & discovery (driver)

- [ ] Nearby parking search (PostGIS spatial queries)
- [ ] Nearby landmarks
- [ ] Recommendations

### Phase 4 — Bookings & billing

- [ ] Booking/reservation flow (see below for Redis)
- [ ] Parking history
- [ ] Parking time & amount calculation (server-side)
- [ ] Real-time rider-to-spot distance (SignalR or polling; math in PostGIS)
- [ ] Payment gateways (eSewa / Khalti / IME Pay / Fonepay) + webhooks
- [ ] Payment QRs

### Phase 5 — Scale & hardening

- [ ] Redis caching + booking availability locks
- [ ] Unit tests (xUnit)
- [ ] Production hardening review

## Key Design Decisions

1. **Dual-role users** -- No separate landlord/tenant roles. A single `User` who creates a `ParkingSpace` listing becomes a landlord. All users are drivers.
2. **OTP for everything** -- Both registration and login use OTP. No passwords. Mobile-first UX.
3. **Refresh token rotation** -- Each refresh request invalidates the old token and issues a new one. Prevents replay attacks.
4. **Theft detection** -- If a revoked refresh token is reused, all tokens for that user are revoked.
5. **Clean Architecture + CQRS** -- Domain has zero dependencies. Write operations are CQRS commands handled in Infrastructure; read operations (queries) will follow the same `IQuery<T>`/dispatcher pattern.
