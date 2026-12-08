import { useState, type FormEvent } from 'react';
import { addDays, api, isoDate, money, shortDate, type Availability, type Reservation } from '../api';
import { ErrorNote, PageHead } from '../ui';

const today = isoDate(new Date());

export function Book() {
  const [arrival, setArrival] = useState(today);
  const [departure, setDeparture] = useState(addDays(today, 2));
  const [adults, setAdults] = useState(2);
  const [results, setResults] = useState<Availability[]>();
  const [selected, setSelected] = useState<Availability>();
  const [guest, setGuest] = useState({ firstName: '', lastName: '', email: '', phone: '' });
  const [confirmation, setConfirmation] = useState<Reservation>();
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  const search = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(undefined);
    setSelected(undefined);
    setConfirmation(undefined);
    try {
      setResults(await api.availability(arrival, departure, adults));
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setBusy(false);
    }
  };

  const book = async (e: FormEvent) => {
    e.preventDefault();
    if (!selected) return;
    setBusy(true);
    setError(undefined);
    try {
      const reservation = await api.createReservation({
        roomTypeId: selected.roomTypeId,
        arrival,
        departure,
        adults,
        guest: { ...guest, phone: guest.phone || null },
      });
      setConfirmation(reservation);
      setSelected(undefined);
      setResults(undefined);
      setGuest({ firstName: '', lastName: '', email: '', phone: '' });
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHead title="New booking" />
      <ErrorNote message={error} onClose={() => setError(undefined)} />

      {confirmation && (
        <div className="note success" role="status">
          Booked <strong>{confirmation.confirmationCode}</strong> for {confirmation.guest.firstName} {confirmation.guest.lastName}:{' '}
          {confirmation.roomTypeName}, {shortDate(confirmation.arrival)} → {shortDate(confirmation.departure)},{' '}
          {money(confirmation.totalAmount)}.
        </div>
      )}

      <form className="card search" onSubmit={search}>
        <label>
          Arrival
          <input type="date" value={arrival} min={today} onChange={(e) => setArrival(e.target.value)} required />
        </label>
        <label>
          Departure
          <input type="date" value={departure} min={addDays(arrival, 1)} onChange={(e) => setDeparture(e.target.value)} required />
        </label>
        <label>
          Adults
          <input type="number" min={1} max={10} value={adults} onChange={(e) => setAdults(Number(e.target.value))} required />
        </label>
        <button className="primary" disabled={busy}>
          Search
        </button>
      </form>

      {results && (
        <section className="card">
          <h2>Available room types</h2>
          {results.length === 0 && <p className="muted">No room type sleeps {adults} adults.</p>}
          <div className="offers">
            {results.map((r) => (
              <button
                key={r.roomTypeId}
                type="button"
                className={`offer ${selected?.roomTypeId === r.roomTypeId ? 'selected' : ''}`}
                disabled={r.availableRooms === 0}
                onClick={() => setSelected(r)}
              >
                <span className="offer-name">{r.name}</span>
                <span className="muted small">Sleeps {r.capacity}</span>
                <span className="offer-price">{money(r.totalAmount)}</span>
                <span className="muted small">
                  {money(r.nightlyRate)} × {r.nights} night{r.nights === 1 ? '' : 's'}
                </span>
                <span className={r.availableRooms === 0 ? 'sold-out' : 'left'}>
                  {r.availableRooms === 0 ? 'Sold out' : `${r.availableRooms} left`}
                </span>
              </button>
            ))}
          </div>
        </section>
      )}

      {selected && (
        <form className="card guest-form" onSubmit={book}>
          <h2>Guest for {selected.name}</h2>
          <label>
            First name
            <input value={guest.firstName} onChange={(e) => setGuest({ ...guest, firstName: e.target.value })} required maxLength={100} />
          </label>
          <label>
            Last name
            <input value={guest.lastName} onChange={(e) => setGuest({ ...guest, lastName: e.target.value })} required maxLength={100} />
          </label>
          <label>
            Email
            <input type="email" value={guest.email} onChange={(e) => setGuest({ ...guest, email: e.target.value })} required />
          </label>
          <label>
            Phone <span className="muted">(optional)</span>
            <input type="tel" value={guest.phone} onChange={(e) => setGuest({ ...guest, phone: e.target.value })} maxLength={40} />
          </label>
          <button className="primary" disabled={busy}>
            Book for {money(selected.totalAmount)}
          </button>
        </form>
      )}
    </>
  );
}
