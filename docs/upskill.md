# Event Booking (.NET) Upskill Notes

This is the ASP.NET Core + React twin of the TypeScript `20-event-booking` app (also a standalone repo, [elirc/newcodex3-20-event-booking](https://github.com/elirc/newcodex3-20-event-booking)). It is much smaller than the TypeScript version: one [Program.cs](../server/Program.cs) (117 lines) with in-memory lists, no database, no email sender, and no auth. Read it to learn the booking rules in C#, and to practice spotting where an in-memory prototype differs from production.

## Before You Start

- [EventBooking.Api.csproj](../server/EventBooking.Api.csproj) targets `net8.0` with the Web SDK and has zero `PackageReference`s, so `dotnet run --project server` should be all it needs. That was **not** run for this guide.
- All state is in process memory ([Program.cs](../server/Program.cs#L6-L16)) and resets on restart. One seeded event, `evt-1`, with General (120 capacity, 73 sold, limit 4) and Workshop (20 capacity, 18 sold, limit 2).
- The client ([App.tsx](../client/src/App.tsx)) never calls the API (`fetch` appears 0 times in `client/src`), but its two ticket types copy the server's seed numbers exactly.
- There are no tests. Every exercise below is checkable with `grep`, `node -e`, or by reading.

## API Map

`grep -c "app.Map" server/Program.cs` prints `5`:

| Route | Lines | What it does |
| --- | --- | --- |
| `GET /api/events` | [L18](../server/Program.cs#L18) | Lists events with live `Sold` counts |
| `POST /api/events` | [L20-L25](../server/Program.cs#L20-L25) | Creates an event; `OrganizerId` comes from the body; no lock, no auth |
| `POST /api/bookings` | [L27-L49](../server/Program.cs#L27-L49) | Under `bookingLock`: 404 unknown event/ticket, 400 if `SeatCount` outside `1..PerOrderLimit`, 202 + waitlist entry if it would exceed capacity, else increments `Sold`, creates a booking, builds QR tickets, returns 201 |
| `POST /api/bookings/{bookingId}/cancel` | [L51-L67](../server/Program.cs#L51-L67) | Under `bookingLock`: marks `Cancelled` (idempotent: a second cancel returns 200 unchanged), decrements `Sold`, then **promotes the waitlist immediately** |
| `GET /api/events/{eventId}/waitlist` | [L69](../server/Program.cs#L69) | Returns waitlist entries, including attendee emails, to any caller |

## How This Differs From The TypeScript Twin

Do not carry TypeScript claims over; these are the real differences.

| Topic | TypeScript twin | This .NET app |
| --- | --- | --- |
| Capacity guard | `SELECT ... FOR UPDATE` on the ticket type row in Postgres | One process-wide `lock (bookingLock)` ([L29](../server/Program.cs#L29), [L53](../server/Program.cs#L53)). Correct for one instance only |
| Per-user limit | Per request **and** cumulative across the user's confirmed bookings | Per request only ([L34](../server/Program.cs#L34)); the same email can book again and again |
| Waitlist promotion | Separate job; only sends an email, reserves nothing | Runs inside cancel and **creates confirmed bookings** directly ([L73-L87](../server/Program.cs#L73-L87)) |
| QR tickets | Persisted `Ticket` rows with a PNG data URL | Built in the response only ([L46](../server/Program.cs#L46)); never stored, so nothing could ever scan them. Promoted bookings get no tickets at all |
| Email | Outbox row + Resend worker | None. The receipt just contains the string `"confirmation-email-queued"` ([L47](../server/Program.cs#L47)) |
| Identity | Demo headers | No identity at all; `AttendeeEmail` and `OrganizerId` are request fields |

## Findings Worth Explaining

- **"Signed" QR is just Base64.** `SignQrPayload` ([L89](../server/Program.cs#L89)) Base64-encodes `"{bookingId}:{n}:signed"`. No key, no HMAC.
- **Anyone can cancel anyone's booking.** Cancel takes only `bookingId` ([L51](../server/Program.cs#L51)), and ids are sequential (`bk-1`, `bk-2`, ...).
- **Waitlist ids can collide.** Ids are `wl-{waitlist.Count + 1}` ([L38](../server/Program.cs#L38)), and promotion removes entries ([L82](../server/Program.cs#L82)), so `Count` shrinks and a later entry can reuse an id still in the list.
- **Promotion skips ahead.** The loop `continue`s past an entry that does not fit ([L78](../server/Program.cs#L78)), so a later, smaller request can be promoted before an older, larger one. Decide whether that is "fair" and say so in an interview.
- **Unlocked shared state.** `POST /api/events` adds to `events`, and both `GET` routes enumerate lists, without taking `bookingLock`. `List<T>` is not thread-safe.
- **Unused status.** `BookingStatus.CheckedIn` ([L117](../server/Program.cs#L117)) is never assigned; there is no check-in endpoint.

## Exercises

1. **Decode a "signed" payload.** Goal: prove the QR payload is not signed.
   **Check:** `node -e 'const s=Buffer.from("bk-1:1:signed").toString("base64");console.log(s, Buffer.from(s,"base64").toString())'` prints `YmstMToxOnNpZ25lZA== bk-1:1:signed`, the same bytes `SignQrPayload("bk-1", 1)` returns. Sketch a real version with `HMACSHA256` and a server-side key.

2. **Count the lock sites.** Goal: list every mutation of shared state and whether it is locked.
   **Check:** `grep -n "lock (" server/Program.cs` prints lines 29 and 53. Your list should flag `events.Add` at L23 as unlocked.

3. **Reproduce the waitlist id collision.** Goal: show two live entries can share an id.
   **Check:** `node -e 'const w=[];const add=()=>w.push("wl-"+(w.length+1));add();add();w.splice(0,1);add();console.log(w.join(","))'` prints `wl-2,wl-2`, mirroring L38 and L82. Propose a fix (a monotonic counter or `Guid`).

4. **Add a cumulative per-attendee limit on paper.** Goal: match the TypeScript twin's rule.
   **Check:** your guard sits after [L34](../server/Program.cs#L34) and sums `SeatCount` over `bookings` with the same `AttendeeEmail`, `TicketTypeId`, and `Status == Confirmed`.

5. **Find the id generators.** Goal: list every id built from a list count and say which can collide.
   **Check:** `grep -n "wl-\|bk-\|evt-" server/Program.cs` prints lines 9, 22, 38, 44, and 80. Bookings and events are never removed, so only `wl-` can collide; `evt-` can still race because L23 is unlocked.

6. **Mock vs server parity.** Goal: confirm the client's numbers match the server seed.
   **Check:** `grep -n "sold:" client/src/App.tsx` and `grep -n "new(\"tt-" server/Program.cs` show the same ids, prices, capacities, sold counts, and limits. The client's `book()` ([L19-L26](../client/src/App.tsx#L19-L26)) checks remaining seats but not the per-order limit; typing past the input's `max` is allowed.

## Interview Prompts

- What happens if two people book the last seat at the same time? (Here: the `lock` serializes them in one process. With two instances: oversell.)
- Why should QR payloads be signed, and what does this code's "signature" actually prove?
- Should promotion create a booking (this app) or just notify (the TypeScript twin)? What about payment?
- How do you promote waitlisted attendees fairly when requests have different sizes?

## Next Steps (From The README)

Replace the lock with EF Core transactions and a row lock, add an `IEmailSender`, add QR rendering and a scan endpoint (using `CheckedIn`), and add a test for two attendees booking the final seat.

## Verification Notes

Re-verified on 2026-10-06 by reading every file in this repo. All grep and `node -e` checks above were executed and their outputs quoted. `dotnet` was not run; buildability is inferred from the csproj only.
