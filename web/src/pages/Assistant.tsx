import { useEffect, useRef, useState, type FormEvent } from 'react';
import { api, ApiError, type ChatTurn } from '../api';
import { ErrorNote, PageHead } from '../ui';

const suggestions = [
  "What's today's occupancy, and who is still arriving?",
  'Do you have a room for 3 adults from next Friday for two nights?',
  'Find the reservation for Rossi.',
];

export function Assistant() {
  const [messages, setMessages] = useState<ChatTurn[]>([]);
  const [draft, setDraft] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const endRef = useRef<HTMLDivElement>(null);

  // Braces matter: an effect may only return a cleanup function, and scrollIntoView returns a Promise in newer browsers.
  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages, busy]);

  const send = async (text: string) => {
    const content = text.trim();
    if (!content || busy) return;
    const conversation: ChatTurn[] = [...messages, { role: 'user', content }];
    setMessages(conversation);
    setDraft('');
    setBusy(true);
    setError(undefined);
    try {
      const { reply } = await api.chat(conversation);
      setMessages([...conversation, { role: 'assistant', content: reply }]);
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 503
          ? 'The assistant is off: set Assistant:ApiKey for the API (see README).'
          : e instanceof Error
            ? e.message
            : String(e),
      );
    } finally {
      setBusy(false);
    }
  };

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    void send(draft);
  };

  return (
    <>
      <PageHead title="Front-desk assistant">
        {messages.length > 0 && (
          <button onClick={() => setMessages([])} disabled={busy}>
            New conversation
          </button>
        )}
      </PageHead>
      <ErrorNote message={error} onClose={() => setError(undefined)} />

      <section className="card chat">
        <div className="chat-log">
          {messages.length === 0 && (
            <div className="chat-empty">
              <p className="muted">Ask about availability, today's arrivals or a guest's booking. The assistant answers from live hotel data.</p>
              <div className="suggestions">
                {suggestions.map((s) => (
                  <button key={s} onClick={() => void send(s)}>
                    {s}
                  </button>
                ))}
              </div>
            </div>
          )}
          {messages.map((m, i) => (
            <div key={i} className={`bubble ${m.role}`}>
              {m.content}
            </div>
          ))}
          {busy && <div className="bubble assistant muted">Checking…</div>}
          <div ref={endRef} />
        </div>
        <form className="chat-input" onSubmit={onSubmit}>
          <input
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            placeholder="Ask the assistant…"
            aria-label="Message"
            maxLength={4000}
          />
          <button className="primary" disabled={busy || !draft.trim()}>
            Send
          </button>
        </form>
      </section>
    </>
  );
}
