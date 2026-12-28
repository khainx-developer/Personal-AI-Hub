import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";
import { NAV_ITEMS, PLACEHOLDER_TEXT } from "./navigation";

const fetchMock = vi.fn();
const xhrOpen = vi.fn();

beforeEach(() => {
  fetchMock.mockReset();
  xhrOpen.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.stubGlobal(
    "XMLHttpRequest",
    class {
      open = xhrOpen;
    },
  );
  localStorage.clear();
  sessionStorage.clear();
});

async function submitLogin(username = "admin", password = "test-password") {
  const user = userEvent.setup();
  await user.type(screen.getByLabelText("Username"), username);
  await user.type(screen.getByLabelText("Password"), password);
  await user.click(screen.getByRole("button", { name: "Sign in" }));
  return user;
}

describe("App", () => {
  it("shows only the login form first", () => {
    render(<App />);

    expect(screen.getByLabelText("Username")).toBeInTheDocument();
    expect(screen.getByLabelText("Password")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Sign in" })).toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    expect(screen.queryByText(PLACEHOLDER_TEXT)).not.toBeInTheDocument();
  });

  it("shows the navigation after a successful login", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    render(<App />);

    await submitLogin();

    const nav = await screen.findByRole("navigation");
    const labels = within(nav)
      .getAllByRole("listitem")
      .map((li) => li.textContent);
    expect(labels).toEqual(["Knowledge", "Documents", "Search", "AI", "Automation", "Integrations", "Notifications"]);
    expect(labels).toEqual(NAV_ITEMS.map((i) => i.label));
    expect(screen.queryByLabelText("Username")).not.toBeInTheDocument();
  });

  it("keeps the login form and shows an error on a wrong password", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));
    render(<App />);

    await submitLogin("admin", "wrong");

    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Username")).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("tells the user to wait when the sign-in is rate limited", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 429 }));
    render(<App />);

    await submitLogin("admin", "wrong");

    expect(await screen.findByRole("alert")).toHaveTextContent("Too many sign-in attempts");
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
  });

  it("shows a generic error when the network fails", async () => {
    fetchMock.mockRejectedValue(new TypeError("network down"));
    render(<App />);

    await submitLogin();

    expect(await screen.findByRole("alert")).toHaveTextContent("Something went wrong");
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
  });

  it("shows placeholder content for the selected entry", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    render(<App />);
    const user = await submitLogin();
    await screen.findByRole("navigation");

    await user.click(screen.getByRole("button", { name: "Documents" }));
    expect(screen.getByRole("heading", { name: "Documents" })).toBeInTheDocument();
    expect(screen.getByText(PLACEHOLDER_TEXT)).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Search" }));
    expect(screen.getByRole("heading", { name: "Search" })).toBeInTheDocument();
    expect(screen.getByText(PLACEHOLDER_TEXT)).toBeInTheDocument();
  });

  it("calls only the login endpoint, once, and never opens XMLHttpRequest", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    render(<App />);
    const user = await submitLogin();
    await screen.findByRole("navigation");
    await user.click(screen.getByRole("button", { name: "Documents" }));
    await user.click(screen.getByRole("button", { name: "AI" }));

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe("/api/auth/login");
    expect(init.method).toBe("POST");
    expect(init.credentials).toBe("same-origin");
    expect(xhrOpen).not.toHaveBeenCalled();
  });

  it("sends the credentials as JSON and stores nothing in web storage", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    render(<App />);

    await submitLogin("admin", "test-password");
    await screen.findByRole("navigation");

    const init = fetchMock.mock.calls[0][1] as RequestInit;
    expect(JSON.parse(init.body as string)).toEqual({ username: "admin", password: "test-password" });
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
  });

  it("returns to the login view after a successful sign-out", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));
    render(<App />);
    const user = await submitLogin();
    await screen.findByRole("navigation");

    await user.click(screen.getByRole("button", { name: "Sign out" }));

    expect(await screen.findByLabelText("Username")).toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    const [url, init] = fetchMock.mock.calls[1] as [string, RequestInit];
    expect(url).toBe("/api/auth/logout");
    expect(init.method).toBe("POST");
  });

  it("stays signed in and shows an error when sign-out returns 500", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 500 }));
    render(<App />);
    const user = await submitLogin();
    await screen.findByRole("navigation");

    await user.click(screen.getByRole("button", { name: "Sign out" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Sign-out failed");
    expect(screen.getByRole("navigation")).toBeInTheDocument();
  });

  it("stays signed in and shows an error when sign-out hits a network error", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));
    fetchMock.mockRejectedValueOnce(new TypeError("network down"));
    render(<App />);
    const user = await submitLogin();
    await screen.findByRole("navigation");

    await user.click(screen.getByRole("button", { name: "Sign out" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Sign-out failed");
    expect(screen.getByRole("navigation")).toBeInTheDocument();
  });
});
