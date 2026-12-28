// The only network code in the app. The request type is hand-written on purpose:
// there is no generated API client yet.
export type LoginResult = "signedIn" | "rejected" | "rateLimited";

export async function login(username: string, password: string, signal?: AbortSignal): Promise<LoginResult> {
  const response = await fetch("/api/auth/login", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ username, password }),
    credentials: "same-origin",
    signal,
  });
  if (response.status === 204) return "signedIn";
  if (response.status === 401) return "rejected";
  if (response.status === 429) return "rateLimited";
  throw new Error(`Unexpected login status ${response.status}`);
}
