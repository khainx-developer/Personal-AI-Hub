// Resolves true only when the server confirms the session is ended (204).
export async function logout(signal?: AbortSignal): Promise<boolean> {
  const response = await fetch("/api/auth/logout", {
    method: "POST",
    credentials: "same-origin",
    signal,
  });
  return response.status === 204;
}
