# Event Booking Upskill Notes

## Core patterns

- Lock the ticket type row while checking and incrementing sold count.
- Keep booking creation, ticket issuance, and inventory mutation in one transaction.
- Send email after commit, ideally by writing an outbox record and letting a worker deliver it.
- QR codes should contain signed opaque ticket tokens, not raw user data.
- Waitlist promotion should be deterministic: oldest eligible entry first.

## Production checklist

- `SELECT ... FOR UPDATE` around ticket capacity.
- Per-order seat limits enforced on the server.
- Idempotency key for payment and booking retries.
- Email retry strategy with dead-letter handling.
- Ticket scan endpoint validates status and prevents double check-in.

## Interview prompts

- What happens if two people book the last seat simultaneously?
- Why should QR payloads be signed?
- How do you promote waitlisted attendees fairly?
- Where would you place payment authorization in the transaction flow?
