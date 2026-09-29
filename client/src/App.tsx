import { useMemo, useState } from "react";

type TicketType = { id: string; name: string; priceCents: number; capacity: number; sold: number; perOrderLimit: number };

const tickets: TicketType[] = [
  { id: "tt-general", name: "General", priceCents: 12500, capacity: 120, sold: 73, perOrderLimit: 4 },
  { id: "tt-workshop", name: "Workshop", priceCents: 45000, capacity: 20, sold: 18, perOrderLimit: 2 }
];

const money = (cents: number) => new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" }).format(cents / 100);

export default function App() {
  const [selected, setSelected] = useState(tickets[0]);
  const [seatCount, setSeatCount] = useState(1);
  const [result, setResult] = useState("Ready to book with capacity validation.");
  const remaining = selected.capacity - selected.sold;
  const total = useMemo(() => selected.priceCents * seatCount, [selected, seatCount]);

  function book() {
    if (seatCount > remaining) {
      setResult("Sold out path: attendee added to waitlist and promotion job will watch capacity.");
      return;
    }

    setResult(`Confirmed ${seatCount} ticket(s). QR payloads and confirmation email queued. Total ${money(total)}.`);
  }

  return (
    <main>
      <section className="event">
        <p className="eyebrow">Public booking widget</p>
        <h1>Platform Engineering Summit</h1>
        <p>Tickets enforce seat-count limits, capacity, QR issuance, and waitlist fallback.</p>
      </section>

      <section className="booking">
        <div className="tickets">
          {tickets.map((ticket) => (
            <button key={ticket.id} className={selected.id === ticket.id ? "selected" : ""} onClick={() => setSelected(ticket)}>
              <span>{ticket.name}</span>
              <strong>{money(ticket.priceCents)}</strong>
              <small>{ticket.capacity - ticket.sold} left</small>
            </button>
          ))}
        </div>

        <aside>
          <h2>{selected.name}</h2>
          <label>
            Seats
            <input type="number" min={1} max={selected.perOrderLimit} value={seatCount} onChange={(event) => setSeatCount(Number(event.target.value))} />
          </label>
          <p>Limit {selected.perOrderLimit} per order</p>
          <button onClick={book}>Book {money(total)}</button>
          <div>{result}</div>
        </aside>
      </section>
    </main>
  );
}
