var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var bookingLock = new object();
var events = new List<EventListing>
{
    new("evt-1", "Platform Engineering Summit", "organizer-1", DateTimeOffset.UtcNow.AddDays(30), new List<TicketType>
    {
        new("tt-general", "General", 12500, 120, 73, 4),
        new("tt-workshop", "Workshop", 45000, 20, 18, 2)
    })
};
var bookings = new List<Booking>();
var waitlist = new List<WaitlistEntry>();

app.MapGet("/api/events", () => Results.Ok(events));

app.MapPost("/api/events", (CreateEventRequest request) =>
{
    var listing = new EventListing($"evt-{events.Count + 1}", request.Title, request.OrganizerId, request.StartsAt, request.Tickets.Select(ticket => new TicketType($"tt-{Guid.NewGuid():N}", ticket.Name, ticket.PriceCents, ticket.Capacity, 0, ticket.PerOrderLimit)).ToList());
    events.Add(listing);
    return Results.Created($"/api/events/{listing.Id}", listing);
});

app.MapPost("/api/bookings", (BookTicketsRequest request) =>
{
    lock (bookingLock)
    {
        var listing = events.FirstOrDefault(item => item.Id == request.EventId);
        var ticket = listing?.Tickets.FirstOrDefault(item => item.Id == request.TicketTypeId);
        if (listing is null || ticket is null) return Results.NotFound();
        if (request.SeatCount < 1 || request.SeatCount > ticket.PerOrderLimit) return Results.BadRequest("Seat count is outside the ticket limit.");

        if (ticket.Sold + request.SeatCount > ticket.Capacity)
        {
            var entry = new WaitlistEntry($"wl-{waitlist.Count + 1}", request.EventId, request.TicketTypeId, request.AttendeeEmail, request.SeatCount, DateTimeOffset.UtcNow);
            waitlist.Add(entry);
            return Results.Accepted($"/api/waitlist/{entry.Id}", entry);
        }

        ticket.Sold += request.SeatCount;
        var booking = new Booking($"bk-{bookings.Count + 1}", request.EventId, request.TicketTypeId, request.AttendeeEmail, request.SeatCount, BookingStatus.Confirmed, DateTimeOffset.UtcNow);
        bookings.Add(booking);
        var tickets = Enumerable.Range(1, request.SeatCount).Select(index => new Ticket($"qr-{booking.Id}-{index}", booking.Id, SignQrPayload(booking.Id, index))).ToArray();
        return Results.Created($"/api/bookings/{booking.Id}", new BookingReceipt(booking, tickets, "confirmation-email-queued"));
    }
});

app.MapPost("/api/bookings/{bookingId}/cancel", (string bookingId) =>
{
    lock (bookingLock)
    {
        var booking = bookings.FirstOrDefault(item => item.Id == bookingId);
        if (booking is null) return Results.NotFound();
        if (booking.Status == BookingStatus.Cancelled) return Results.Ok(booking);

        booking.Status = BookingStatus.Cancelled;
        var listing = events.First(item => item.Id == booking.EventId);
        var ticket = listing.Tickets.First(item => item.Id == booking.TicketTypeId);
        ticket.Sold -= booking.SeatCount;

        var promoted = PromoteWaitlist(ticket, booking.EventId);
        return Results.Ok(new { booking, promoted });
    }
});

app.MapGet("/api/events/{eventId}/waitlist", (string eventId) => Results.Ok(waitlist.Where(item => item.EventId == eventId)));

app.Run();

IReadOnlyList<Booking> PromoteWaitlist(TicketType ticket, string eventId)
{
    var promoted = new List<Booking>();
    foreach (var entry in waitlist.Where(item => item.EventId == eventId && item.TicketTypeId == ticket.Id).OrderBy(item => item.JoinedAt).ToList())
    {
        if (ticket.Sold + entry.SeatCount > ticket.Capacity) continue;
        ticket.Sold += entry.SeatCount;
        var booking = new Booking($"bk-{bookings.Count + 1}", entry.EventId, entry.TicketTypeId, entry.AttendeeEmail, entry.SeatCount, BookingStatus.Confirmed, DateTimeOffset.UtcNow);
        bookings.Add(booking);
        waitlist.Remove(entry);
        promoted.Add(booking);
    }

    return promoted;
}

static string SignQrPayload(string bookingId, int ticketNumber) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{bookingId}:{ticketNumber}:signed"));

record EventListing(string Id, string Title, string OrganizerId, DateTimeOffset StartsAt, List<TicketType> Tickets);
class TicketType(string id, string name, int priceCents, int capacity, int sold, int perOrderLimit)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public int PriceCents { get; } = priceCents;
    public int Capacity { get; } = capacity;
    public int Sold { get; set; } = sold;
    public int PerOrderLimit { get; } = perOrderLimit;
}
class Booking(string id, string eventId, string ticketTypeId, string attendeeEmail, int seatCount, BookingStatus status, DateTimeOffset createdAt)
{
    public string Id { get; } = id;
    public string EventId { get; } = eventId;
    public string TicketTypeId { get; } = ticketTypeId;
    public string AttendeeEmail { get; } = attendeeEmail;
    public int SeatCount { get; } = seatCount;
    public BookingStatus Status { get; set; } = status;
    public DateTimeOffset CreatedAt { get; } = createdAt;
}
record Ticket(string Id, string BookingId, string QrPayload);
record WaitlistEntry(string Id, string EventId, string TicketTypeId, string AttendeeEmail, int SeatCount, DateTimeOffset JoinedAt);
record CreateEventRequest(string Title, string OrganizerId, DateTimeOffset StartsAt, TicketDraft[] Tickets);
record TicketDraft(string Name, int PriceCents, int Capacity, int PerOrderLimit);
record BookTicketsRequest(string EventId, string TicketTypeId, string AttendeeEmail, int SeatCount);
record BookingReceipt(Booking Booking, Ticket[] Tickets, string EmailStatus);
enum BookingStatus { Confirmed, Cancelled, CheckedIn }
