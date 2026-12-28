import { useState } from "react";
import { logout } from "../api/logout";
import { NAV_ITEMS, PLACEHOLDER_TEXT } from "../navigation";

export function AppShell({ onLoggedOut }: { onLoggedOut: () => void }) {
  const [selectedId, setSelectedId] = useState<string>(NAV_ITEMS[0].id);
  const [signOutError, setSignOutError] = useState<string | null>(null);
  const selected = NAV_ITEMS.find((item) => item.id === selectedId) ?? NAV_ITEMS[0];

  async function handleSignOut() {
    setSignOutError(null);
    try {
      if (await logout()) {
        onLoggedOut();
        return;
      }
    } catch {
      // Falls through to the same error as a non-204 answer.
    }
    setSignOutError("Sign-out failed. You are still signed in.");
  }

  return (
    <div className="shell">
      <header className="shell-header">
        Personal AI Hub
        <button type="button" onClick={handleSignOut}>
          Sign out
        </button>
        {signOutError && <p role="alert">{signOutError}</p>}
      </header>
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
