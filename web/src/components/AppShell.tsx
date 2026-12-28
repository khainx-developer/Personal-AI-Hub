import { useState } from "react";
import { NAV_ITEMS, PLACEHOLDER_TEXT } from "../navigation";

export function AppShell() {
  const [selectedId, setSelectedId] = useState<string>(NAV_ITEMS[0].id);
  const selected = NAV_ITEMS.find((item) => item.id === selectedId) ?? NAV_ITEMS[0];

  return (
    <div className="shell">
      <header className="shell-header">Personal AI Hub</header>
      <nav className="shell-nav" aria-label="Main">
        <ul>
          {NAV_ITEMS.map((item) => (
            <li key={item.id}>
              <button
                type="button"
                aria-current={item.id === selected.id ? "page" : undefined}
                onClick={() => setSelectedId(item.id)}
              >
                {item.label}
              </button>
            </li>
          ))}
        </ul>
      </nav>
      <main className="shell-content">
        <h1>{selected.label}</h1>
        <p>{PLACEHOLDER_TEXT}</p>
      </main>
    </div>
  );
}
