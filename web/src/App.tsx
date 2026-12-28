import { useState } from "react";
import { AppShell } from "./components/AppShell";
import { LoginPage } from "./components/LoginPage";

export function App() {
  const [state, setState] = useState<"loggedOut" | "loggedIn">("loggedOut");
  return state === "loggedIn" ? <AppShell /> : <LoginPage onLoggedIn={() => setState("loggedIn")} />;
}
