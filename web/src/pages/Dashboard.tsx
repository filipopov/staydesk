import { api, shortDate, type Reservation } from '../api';
import { ErrorNote, PageHead, useAction, useLoad } from '../ui';

export function Dashboard() {
  const { data, error, loading, reload } = useLoad(api.dashboard);
  const action = useAction(reload);

  return (
    <>
      <PageHead title={data ? `Today · ${shortDate(data.date)}` : 'Today'}>
        <button onClick={reload} disabled={loading}>
          Refresh
        </button>
      </PageHead>
      <ErrorNote message={error ?? action.error} onClose={action.error ? action.clearError : undefined} />

      {data && (
        <>
          <section className="kpis">
            <Kpi label="Occupancy" value={`${data.occupancyPercent}%`} hint={`${data.inHouse} of ${data.sellableRooms} rooms`} />
            <Kpi label="Arrivals" value={data.arrivals.length} hint="still to check in" />
            <Kpi label="Departures" value={data.departures.length} hint="still to check out" />
            <Kpi label="Dirty rooms" value={data.dirtyRooms} hint={`${data.outOfOrderRooms} out of order`} />
          </section>

          <div className="columns">
            <GuestList
              title="Arrivals"
              empty="Everyone due today has checked in."
              reservations={data.arrivals}
              actionLabel="Check in"
              busy={action.busy}
              onAction={(r) => action.run(() => api.checkIn(r.id))}
            />
            <GuestList
              title="Departures"
              empty="No one left to check out."
              reservations={data.departures}
              actionLabel="Check out"
              busy={action.busy}
              onAction={(r) => action.run(() => api.checkOut(r.id))}
            />
          </div>
        </>
      )}
    </>
  );
}

function Kpi({ label, value, hint }: { label: string; value: string | number; hint: string }) {
  return (
    <div className="kpi">
      <div className="kpi-label">{label}</div>
      <div className="kpi-value">{value}</div>
      <div className="kpi-hint">{hint}</div>
    </div>
  );
}

function GuestList(props: {
  title: string;
  empty: string;
  reservations: Reservation[];
  actionLabel: string;
  busy: boolean;
  onAction: (r: Reservation) => void;
}) {
  return (
    <section className="card">
      <h2>
        {props.title} <span className="count">{props.reservations.length}</span>
      </h2>
      {props.reservations.length === 0 ? (
        <p className="muted">{props.empty}</p>
      ) : (
        <ul className="guest-list">
          {props.reservations.map((r) => (
            <li key={r.id}>
              <div>
                <strong>
                  {r.guest.firstName} {r.guest.lastName}
                </strong>
                <div className="muted small">
                  {r.roomTypeName}
                  {r.roomNumber && ` · Room ${r.roomNumber}`} · {r.nights} night{r.nights === 1 ? '' : 's'} · {r.confirmationCode}
                </div>
              </div>
              <button className="primary" disabled={props.busy} onClick={() => props.onAction(r)}>
                {props.actionLabel}
              </button>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
