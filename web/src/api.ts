// Typed client for the StayDesk API. Shapes mirror src/StayDesk.Api/Contracts/Dtos.cs.

export type ReservationStatus = 'Booked' | 'CheckedIn' | 'CheckedOut' | 'Cancelled';
export type HousekeepingStatus = 'Clean' | 'Dirty' | 'OutOfOrder';

export interface Guest {
  id: number;
  firstName: string;
  lastName: string;
  email: string;
  phone: string | null;
}

export interface Reservation {
  id: number;
  confirmationCode: string;
  guest: Guest;
  roomTypeId: number;
  roomTypeName: string;
  roomNumber: string | null;
  arrival: string;
  departure: string;
  nights: number;
  adults: number;
  status: ReservationStatus;
  totalAmount: number;
  createdAt: string;
}

export interface Availability {
  roomTypeId: number;
  code: string;
  name: string;
  capacity: number;
  nightlyRate: number;
  nights: number;
  totalAmount: number;
  availableRooms: number;
}

export interface Room {
  id: number;
  number: string;
  roomTypeId: number;
  roomTypeCode: string;
  housekeeping: HousekeepingStatus;
  occupiedBy: string | null;
  reservationId: number | null;
}

export interface Dashboard {
  date: string;
  sellableRooms: number;
  inHouse: number;
  occupancyPercent: number;
  dirtyRooms: number;
  outOfOrderRooms: number;
  arrivals: Reservation[];
  departures: Reservation[];
}

export interface NewReservation {
  roomTypeId: number;
  arrival: string;
  departure: string;
  adults: number;
  guest: { firstName: string; lastName: string; email: string; phone: string | null };
}

export interface ChatTurn {
  role: 'user' | 'assistant';
  content: string;
}

/** An RFC 9457 problem response, surfaced to the UI as a readable message. */
export class ApiError extends Error {
  constructor(public status: number, message: string, public code?: string) {
    super(message);
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api${path}`, {
    ...init,
    headers: { 'Content-Type': 'application/json', ...init?.headers },
  });
  if (!response.ok) {
    let message = `${response.status} ${response.statusText}`;
    let code: string | undefined;
    try {
      const problem = await response.json();
      code = problem.code;
      message = problem.detail ?? firstValidationError(problem.errors) ?? problem.title ?? message;
    } catch {
      // Not a JSON problem body; keep the status line as the message.
    }
    throw new ApiError(response.status, message, code);
  }
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T);
}

function firstValidationError(errors?: Record<string, string[]>): string | undefined {
  return errors ? Object.values(errors).flat()[0] : undefined;
}

const post = <T>(path: string, body?: unknown) =>
  request<T>(path, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) });

export const api = {
  dashboard: () => request<Dashboard>('/dashboard/today'),
  availability: (arrival: string, departure: string, adults: number) =>
    request<Availability[]>(`/availability?arrival=${arrival}&departure=${departure}&adults=${adults}`),
  reservations: (params: { status?: string; date?: string; search?: string }) => {
    const query = new URLSearchParams(Object.entries(params).filter(([, v]) => v) as [string, string][]);
    return request<Reservation[]>(`/reservations?${query}`);
  },
  createReservation: (body: NewReservation) => post<Reservation>('/reservations', body),
  cancel: (id: number) => post<Reservation>(`/reservations/${id}/cancel`),
  checkIn: (id: number, roomId?: number) => post<Reservation>(`/reservations/${id}/check-in`, { roomId: roomId ?? null }),
  checkOut: (id: number) => post<Reservation>(`/reservations/${id}/check-out`),
  rooms: () => request<Room[]>('/rooms'),
  setHousekeeping: (roomId: number, status: HousekeepingStatus) =>
    request<void>(`/rooms/${roomId}/housekeeping`, { method: 'PUT', body: JSON.stringify({ status }) }),
  chat: (messages: ChatTurn[]) => post<{ reply: string }>('/assistant/chat', { messages }),
};

export const money = (amount: number) =>
  new Intl.NumberFormat('en-IE', { style: 'currency', currency: 'EUR' }).format(amount);

/** Local calendar date as yyyy-MM-dd (never toISOString, which shifts to UTC). */
export function isoDate(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function addDays(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number);
  return isoDate(new Date(y, m - 1, d + days));
}

export const shortDate = (iso: string) => {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d).toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' });
};
