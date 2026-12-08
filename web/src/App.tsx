import { useEffect, useState } from 'react';
import { Dashboard } from './pages/Dashboard';
import { Book } from './pages/Book';
import { Reservations } from './pages/Reservations';
import { Housekeeping } from './pages/Housekeeping';
import { Assistant } from './pages/Assistant';

const views = {
  today: { label: 'Today', component: Dashboard },
  book: { label: 'New booking', component: Book },
  reservations: { label: 'Reservations', component: Reservations },
  housekeeping: { label: 'Housekeeping', component: Housekeeping },
  assistant: { label: 'Assistant', component: Assistant },
} as const;

type View = keyof typeof views;

const fromHash = (): View => {
  const name = window.location.hash.slice(1);
  return name in views ? (name as View) : 'today';
};

export function App() {
  const [view, setView] = useState<View>(fromHash);

  useEffect(() => {
    const onHash = () => setView(fromHash());
    window.addEventListener('hashchange', onHash);
    return () => window.removeEventListener('hashchange', onHash);
  }, []);

  const Page = views[view].component;

  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand">
          <span className="logo" aria-hidden>
            SD
          </span>
          StayDesk
        </div>
        <nav>
          {(Object.keys(views) as View[]).map((key) => (
            <a key={key} href={`#${key}`} className={key === view ? 'active' : undefined}>
              {views[key].label}
            </a>
          ))}
        </nav>
      </header>
      <main>
        <Page />
      </main>
    </div>
  );
}
