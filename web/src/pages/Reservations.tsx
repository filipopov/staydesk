import { useState } from 'react';
import { api, money, shortDate, type ReservationStatus } from '../api';
import { ErrorNote, PageHead, StatusPill, useAction, useLoad } from '../ui';

const statuses: ReservationStatus[] = ['Booked', 'CheckedIn', 'CheckedOut', 'Cancelled'];

export function Reservations() {
  const [status, setStatus] = useState('');
  const [search, setSearch] = useState('');
  const { data, error, loading, reload } = useLoad(() => api.reservations({ status, search }), [status, search]);
  const action = useAction(reload);

  return (
    <>
      <PageHead title="Reservations">
        <input
          type="search"
          placeholder="Name, email or code"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          aria-label="Search reservations"
        />
        <select value={status} onChange={(e) => setStatus(e.target.value)} aria-label="Filter by status">
          <option value="">All statuses</option>
          {statuses.map((s) => (
            <option key={s} value={s}>
              {s}
            </option>
          ))}
        </select>
      </PageHead>
      <ErrorNote message={error ?? action.error} onClose={action.error ? action.clearError : undefined} />

      <section className="card table-card">
        <table>
          <thead>
            <tr>
              <th>Code</th>
              <th>Guest</th>
              <th>Stay</th>
              <th>Room</th>
              <th className="num">Total</th>
              <th>Status</th>
              <th aria-label="Actions" />
            </tr>
          </thead>
          <tbody>
            {data?.map((r) => (
              <tr key={r.id}>
                <td className="mono">{r.confirmationCode}</td>
                <td>
                  {r.guest.firstName} {r.guest.lastName}
                  <div className="muted small">{r.guest.email}</div>
                </td>
                <td className="nowrap">
                  {shortDate(r.arrival)} → {shortDate(r.departure)}
                  <div className="muted small">
                    {r.nights} night{r.nights === 1 ? '' : 's'} · {r.adults} adult{r.adults === 1 ? '' : 's'}
                  </div>
                </td>
                <td>
                  {r.roomTypeName}
                  {r.roomNumber && <div className="muted small">Room {r.roomNumber}</div>}
                </td>
                <td className="num">{money(r.totalAmount)}</td>
                <td>
                  <StatusPill status={r.status} />
                </td>
                <td className="row-actions">
                  {r.status === 'Booked' && (
                    <>
                      <button disabled={action.busy} onClick={() => action.run(() => api.checkIn(r.id))}>
                        Check in
                      </button>
                      <button className="danger" disabled={action.busy} onClick={() => action.run(() => api.cancel(r.id))}>
                        Cancel
                      </button>
                    </>
                  )}
                  {r.status === 'CheckedIn' && (
                    <button disabled={action.busy} onClick={() => action.run(() => api.checkOut(r.id))}>
                      Check out
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {!loading && data?.length === 0 && <p className="muted pad">No reservations match.</p>}
      </section>
    </>
  );
}
