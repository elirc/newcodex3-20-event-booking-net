# 20. Event Booking System (.NET + React)

ASP.NET Core and React TypeScript clone for organizer events, ticket types, bookings, QR tickets, confirmations, and waitlists.

## What is inside

- Minimal API with events, ticket inventory, booking limits, waitlist promotion, and QR-code ticket payloads.
- React booking widget showing ticket capacity and attendee confirmations.
- Docs covering concurrency, transactional email, QR ticket validation, and waitlist jobs.

## Production architecture

- Keep ticket capacity in a row locked with `SELECT ... FOR UPDATE` during booking.
- Commit booking, ticket, and payment intent state in one transaction before sending email.
- Generate QR payloads as signed tokens that resolve to server-side ticket records.
- Promote waitlisted attendees from a background job after cancellation or capacity increase.

## Suggested next steps

1. Replace the in-memory lock with EF Core transaction boundaries.
2. Add Resend or SES behind an `IEmailSender`.
3. Add QR image rendering and ticket scan endpoints.
4. Add tests for two attendees booking the final seat.
