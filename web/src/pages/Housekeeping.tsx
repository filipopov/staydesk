import { api, type HousekeepingStatus, type Room } from '../api';
import { ErrorNote, PageHead, useAction, useLoad } from '../ui';

const labels: Record<HousekeepingStatus, string> = { Clean: 'Clean', Dirty: 'Dirty', OutOfOrder: 'Out of order' };

export function Housekeeping() {
  const { data, error, reload } = useLoad(api.rooms);
  const action = useAction(reload);
  const floors = groupByFloor(data ?? []);

  return (
    <>
      <PageHead title="Housekeeping">
        <span className="legend">
          {(Object.keys(labels) as HousekeepingStatus[]).map((s) => (
            <span key={s} className={`swatch hk-${s}`}>
              {labels[s]}
            </span>
          ))}
        </span>
      </PageHead>
      <ErrorNote message={error ?? action.error} onClose={action.error ? action.clearError : undefined} />

      {floors.map(([floor, rooms]) => (
        <section key={floor} className="card">
          <h2>Floor {floor}</h2>
          <div className="rooms">
            {rooms.map((room) => (
              <div key={room.id} className={`room hk-${room.housekeeping}`}>
                <div className="room-head">
                  <span className="room-number">{room.number}</span>
                  <span className="muted small">{room.roomTypeCode}</span>
                </div>
                <div className="small room-guest">{room.occupiedBy ?? 'Vacant'}</div>
                <div className="room-actions">
                  {room.housekeeping !== 'Clean' && (
                    <button disabled={action.busy} onClick={() => action.run(() => api.setHousekeeping(room.id, 'Clean'))}>
                      Mark clean
                    </button>
                  )}
                  {room.housekeeping === 'Clean' && (
                    <button disabled={action.busy} onClick={() => action.run(() => api.setHousekeeping(room.id, 'Dirty'))}>
                      Mark dirty
                    </button>
                  )}
                  {room.housekeeping !== 'OutOfOrder' && !room.occupiedBy && (
                    <button className="link" disabled={action.busy} onClick={() => action.run(() => api.setHousekeeping(room.id, 'OutOfOrder'))}>
                      Out of order
                    </button>
                  )}
                </div>
              </div>
            ))}
          </div>
        </section>
      ))}
    </>
  );
}

function groupByFloor(rooms: Room[]): [string, Room[]][] {
  const floors = new Map<string, Room[]>();
  for (const room of rooms) {
    const floor = room.number.charAt(0);
    floors.set(floor, [...(floors.get(floor) ?? []), room]);
  }
  return [...floors.entries()];
}
