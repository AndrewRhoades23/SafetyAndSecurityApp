import { useState, useEffect } from "react";
import { getTickets } from "./services/ticketServices.ts";
import {
  getCurrentUser,
  logout,
  type AuthUser,
} from "./services/authServices.ts";
import OfficerView from "./views/OfficerView.tsx";
import AdminView from "./views/AdminView.tsx";
import SellsView from "./views/SellsView.tsx";
import LoginView from "./views/LoginView.tsx";
import { type Ticket } from "./data/tickets.ts";
import "./App.css";


type Role = "officer" | "admin" | "sells";

const ROLES: { id: Role; label: string; sub: string }[] = [
  { id: "officer", label: "Officer", sub: "Field Officer Portal" },
  { id: "admin", label: "Admin Officer", sub: "Administrative Control" },
  { id: "sells", label: "Sells Employee", sub: "Sells Review Portal" },
];

export default function App() {
  const [tickets, setTickets] = useState<Ticket[]>([]);
  const [role, setRole] = useState<Role>("officer");

  const [user, setUser] = useState<AuthUser | null>(null);
  const [checkingSession, setCheckingSession] = useState(true);
  const [sessionError, setSessionError] = useState("");
  const [loggingOut, setLoggingOut] = useState(false);

  // Restore an existing authentication session.
  useEffect(() => {
    let cancelled = false;

    async function restoreSession() {
      try {
        const currentUser = await getCurrentUser();

        if (cancelled) return;

        if (currentUser) {
          setUser(currentUser);

          setRole(
            currentUser.role === "developer"
              ? "officer"
              : currentUser.role
          );
        }
      } catch (error) {
        if (cancelled) return;

        console.error("Error restoring session:", error);

        setSessionError(
          "Unable to connect to the authentication server."
        );
      } finally {
        if (!cancelled) {
          setCheckingSession(false);
        }
      }
    }

    restoreSession();

    return () => {
      cancelled = true;
    };
  }, []);

  // Load tickets only after authentication.
  useEffect(() => {
    if (!user) return;

    let cancelled = false;

    async function loadTickets() {
      try {
        const data = await getTickets();

        if (!cancelled) {
          setTickets(data);
        }
      } catch (error) {
        console.error("Error loading tickets:", error);
      }
    }

    loadTickets();

    return () => {
      cancelled = true;
    };
  }, [user]);

  function handleLogin(authenticatedUser: AuthUser) {
    setTickets([]);
    setSessionError("");

    setRole(
      authenticatedUser.role === "developer"
        ? "officer"
        : authenticatedUser.role
    );

    setUser(authenticatedUser);
  }

  async function handleLogout() {
    if (loggingOut) return;

    setLoggingOut(true);
    setSessionError("");

    try {
      await logout();

      setUser(null);
      setTickets([]);
      setRole("officer");
    } catch (error) {
      console.error("Logout failed:", error);

      setSessionError(
        "Unable to log out. Please try again."
      );
    } finally {
      setLoggingOut(false);
    }
  }

  if (checkingSession) {
    return (
      <div
        style={{
          minHeight: "100vh",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          fontFamily: "var(--font-display)",
          background: "#f3f2f6",
          color: "#241b35",
        }}
      >
        Checking authentication...
      </div>
    );
  }

  if (!user) {
    return (
      <>
        {sessionError && (
          <div
            role="alert"
            style={{
              padding: 12,
              background: "#fef2f2",
              color: "#b91c1c",
              textAlign: "center",
            }}
          >
            {sessionError}
          </div>
        )}

        <LoginView onLogin={handleLogin} />
      </>
    );
  }

  const activeRole =
    user.role === "developer" ? role : user.role;

  const current = ROLES.find((r) => r.id === activeRole)!;

  return (
    <div className="app-container" style={{ fontFamily: "var(--font-body)" }}>
      {/* Top bar */}
      <header className="app-header">
        <div className="flex items-center gap-3">
          <div
            className="w-8 h-8 flex items-center justify-center rounded"
            style={{ background: "var(--color-primary)", fontFamily: "var(--font-display)", fontWeight: 700, fontSize: 13, color: "#fff" }}
          >
            TMS
          </div>
          <div>
            <div style={{ fontFamily: "var(--font-display)", fontWeight: 600, fontSize: 14, color: "var(--color-panel)" }}>
              Traffic Management System
            </div>
            <div style={{ fontFamily: "var(--font-mono)", fontSize: 10, color: "var(--color-ink-muted)", letterSpacing: "0.08em" }}>
              SBU Safety &amp; Security
            </div>
          </div>
        </div>

        {/* Role switcher — developers only */}
        {user.role === "developer" && (
          <div className="app-role-switcher">
            {ROLES.map((r) => (
              <button
                key={r.id}
                onClick={() => setRole(r.id)}
                style={{
                  fontFamily: "var(--font-display)",
                  fontWeight: activeRole === r.id ? 600 : 400,
                  fontSize: 12,
                  padding: "5px 14px",
                  borderRadius: 4,
                  border: "none",
                  cursor: "pointer",
                  transition: "all 0.15s",
                  background:
                    activeRole === r.id
                      ? "var(--color-primary)"
                      : "transparent",
                  color:
                    activeRole === r.id
                      ? "#fff"
                      : "var(--color-ink-muted)",
                }}
              >
                {r.label}
              </button>
            ))}
          </div>
        )}

        {/* Current user badge */}
        <div className="flex items-center gap-3">
          <div className="flex items-center gap-2">
            <div
              className="w-7 h-7 rounded-full flex items-center justify-center"
              style={{
                background: "var(--color-primary)",
                fontFamily: "var(--font-display)",
                fontWeight: 600,
                fontSize: 11,
                color: "#fff",
              }}
            >
              {user.fullName.charAt(0).toUpperCase()}
            </div>

            <div>
              <div
                style={{
                  fontFamily: "var(--font-display)",
                  fontWeight: 500,
                  fontSize: 12,
                  color: "var(--color-panel)",
                }}
              >
                {user.fullName}
              </div>

              <div
                style={{
                  fontFamily: "var(--font-mono)",
                  fontSize: 10,
                  color: "var(--color-ink-muted)",
                  letterSpacing: "0.06em",
                }}
              >
                {user.role === "developer"
                  ? "DEVELOPER"
                  : current.sub.toUpperCase()}
              </div>
            </div>
          </div>

          <button
            type="button"
            onClick={handleLogout}
            disabled={loggingOut}
            style={{
              fontFamily: "var(--font-display)",
              fontSize: 12,
              fontWeight: 500,
              padding: "6px 12px",
              borderRadius: 4,
              border: "1px solid var(--color-ink-muted)",
              background: "transparent",
              color: "var(--color-panel)",
              cursor: loggingOut ? "not-allowed" : "pointer",
              opacity: loggingOut ? 0.6 : 1,
              whiteSpace: "nowrap",
            }}
          >
            {loggingOut ? "Logging out..." : "Logout"}
          </button>
        </div>
      </header>

      {sessionError && (
        <div
          role="alert"
          style={{
            padding: 12,
            background: "#fef2f2",
            color: "#b91c1c",
            textAlign: "center",
          }}
        >
          {sessionError}
        </div>
      )}

      {/* Main */}
      <main className="app-main">
        {activeRole === "officer" && (
          <OfficerView
            tickets={tickets}
            setTickets={setTickets}
          />
        )}

        {activeRole === "admin" && (
          <AdminView
            tickets={tickets}
            setTickets={setTickets}
          />
        )}

        {activeRole === "sells" && (
          <SellsView
            tickets={tickets}
            setTickets={setTickets}
          />
        )}
      </main>
    </div>
  );
}
