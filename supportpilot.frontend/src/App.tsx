import { useEffect, useState } from "react";
import type { SyntheticEvent } from "react";

import {
  login,
  logout,
  getMyProfile,
} from "./services/authService";

import { onSessionExpired } from "./services/apiClient";

import type { ProfileResponse } from "./services/authService";

import { notificationService } from "./services/notificationService";
import type { NotificationMessage } from "./services/notificationService";

import TicketList from "./components/tickets/TicketList";
import TicketDetail from "./components/tickets/TicketDetail";
import CreateTicketForm from "./components/tickets/CreateTicketForm";

import "./App.css";

type TicketView = "list" | "detail" | "create";
type ActivePage = "tickets" | "notifications";

const ACTIVE_PAGE_STORAGE_KEY = "supportpilot_active_page";

function App() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");

  const [profile, setProfile] = useState<ProfileResponse | null>(null);
  const [authChecking, setAuthChecking] = useState(true);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const [signalRConnected, setSignalRConnected] = useState(false);

  const [notifications, setNotifications] = useState<NotificationMessage[]>([]);
  const [ticketRefreshVersion, setTicketRefreshVersion] = useState(0);

  const [ticketView, setTicketView] = useState<TicketView>("list");
  const [selectedTicketId, setSelectedTicketId] = useState("");

  const [activePage, setActivePage] = useState<ActivePage>(() => {
    const saved = localStorage.getItem(ACTIVE_PAGE_STORAGE_KEY);
    return saved === "notifications" ? "notifications" : "tickets";
  });

  useEffect(() => {
    localStorage.setItem(ACTIVE_PAGE_STORAGE_KEY, activePage);
  }, [activePage]);

  useEffect(() => {
    let cancelled = false;

    const unsubscribeNotification =
      notificationService.onNotification((notification) => {
        console.log("SIGNALR NOTIFICATION RECEIVED:", notification);

        setNotifications((previous) => [
          {
            ...notification,
            createdAtUtc:
              notification.createdAtUtc ?? new Date().toISOString(),
          },
          ...previous,
        ]);

        setTicketRefreshVersion((version) => version + 1);
      });

    const unsubscribeSession = onSessionExpired(() => {
      setProfile(null);
      setPassword("");
      setError("Your session has expired. Please sign in again.");

      setTicketView("list");
      setSelectedTicketId("");
      setActivePage("tickets");
      localStorage.removeItem(ACTIVE_PAGE_STORAGE_KEY);

      void notificationService.stop().finally(() => {
        setSignalRConnected(false);
      });
    });

    async function restoreSession() {
      try {
        const profileData = await getMyProfile();

        if (cancelled) return;

        setProfile(profileData);

        await notificationService.start();

        console.log(
          "SIGNALR CONNECTION STARTED:",
          notificationService.state
        );

        if (!cancelled) {
          setSignalRConnected(true);
        }
      } catch {
        if (!cancelled) {
          setProfile(null);
        }
      } finally {
        if (!cancelled) {
          setAuthChecking(false);
        }
      }
    }

    void restoreSession();

    return () => {
      cancelled = true;
      unsubscribeNotification();
      unsubscribeSession();
      void notificationService.stop();
    };
  }, []);

  async function handleLogin(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();

    setError("");
    setLoading(true);

    try {
      await login({ email, password });

      const profileData = await getMyProfile();
      setProfile(profileData);

      setTicketView("list");
      setSelectedTicketId("");
      setActivePage("tickets");

      await notificationService.start();
      setSignalRConnected(true);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "An unexpected error occurred."
      );
    } finally {
      setLoading(false);
    }
  }

  async function handleLogout() {
    setError("");
    setLoading(true);

    try {
      await notificationService.stop();
      setSignalRConnected(false);

      await logout();

      setProfile(null);
      setEmail("");
      setPassword("");
      setNotifications([]);
      setTicketRefreshVersion(0);

      setTicketView("list");
      setSelectedTicketId("");
      setActivePage("tickets");
      localStorage.removeItem(ACTIVE_PAGE_STORAGE_KEY);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Logout failed."
      );
    } finally {
      setLoading(false);
    }
  }

  function handleSelectTicket(ticketId: string) {
    setSelectedTicketId(ticketId);
    setTicketView("detail");
    setActivePage("tickets");
    setError("");
  }

  function handleCreateTicket() {
    setTicketView("create");
    setActivePage("tickets");
    setError("");
  }

  function handleTicketCreated(ticketId: string) {
    setSelectedTicketId(ticketId);
    setTicketView("detail");
    setActivePage("tickets");
    setError("");
  }

  function handleBackToTickets() {
    setSelectedTicketId("");
    setTicketView("list");
    setActivePage("tickets");
    setError("");
  }

  if (authChecking) {
    return (
      <main className="login-page">
        <div className="login-glow login-glow-one" />
        <div className="login-glow login-glow-two" />
        <div className="ticket-state">
          <div className="loading-spinner" />
          <p>Checking session...</p>
        </div>
      </main>
    );
  }

  if (!profile) {
    return (
      <main className="login-page">
        <div className="login-glow login-glow-one" />
        <div className="login-glow login-glow-two" />

        <section className="login-card glass-panel">
          <div className="brand-mark">S</div>

          <div className="login-heading">
            <span className="eyebrow">CUSTOMER SUPPORT PLATFORM</span>
            <h1>SupportPilot</h1>
            <p>Welcome back. Sign in to continue.</p>
          </div>

          <form className="login-form" onSubmit={handleLogin}>
            <div className="form-field">
              <label htmlFor="email">Email address</label>
              <input
                id="email"
                type="email"
                placeholder="you@example.com"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                autoComplete="username"
                required
              />
            </div>

            <div className="form-field">
              <label htmlFor="password">Password</label>
              <input
                id="password"
                type="password"
                placeholder="Enter your password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                autoComplete="current-password"
                required
              />
            </div>

            {error && (
              <div className="alert alert-error" role="alert">
                {error}
              </div>
            )}

            <button
              className="button button-primary login-button"
              type="submit"
              disabled={loading}
            >
              {loading ? "Signing in..." : "Sign in"}
              {!loading && <span aria-hidden="true">→</span>}
            </button>
          </form>

          <div className="login-footer">
            <span className="status-dot status-dot-success" />
            Secure support workspace
          </div>
        </section>

        <p className="login-copyright">
          © {new Date().getFullYear()} SupportPilot
        </p>
      </main>
    );
  }

  const pageTitle =
    activePage === "tickets" ? "Tickets" : "Notifications";

  return (
    <main className="app-shell">
      <aside className="sidebar glass-panel">
        <div className="sidebar-brand">
          <div className="brand-mark brand-mark-small">S</div>
          <div>
            <h1>SupportPilot</h1>
            <span>SUPPORT WORKSPACE</span>
          </div>
        </div>

        <div className="sidebar-section-label">WORKSPACE</div>

        <nav className="sidebar-nav" aria-label="Main navigation">
          <button
            className={`nav-item ${activePage === "tickets" ? "active" : ""}`}
            onClick={() => setActivePage("tickets")}
            type="button"
          >
            <span className="nav-icon">▤</span>
            <span>Tickets</span>
          </button>

          <button
            className={`nav-item ${activePage === "notifications" ? "active" : ""}`}
            onClick={() => setActivePage("notifications")}
            type="button"
          >
            <span className="nav-icon">♧</span>
            <span>Notifications</span>
            {notifications.length > 0 && (
              <span className="nav-count">{notifications.length}</span>
            )}
          </button>
        </nav>

        <div className="sidebar-spacer" />

        <div className="sidebar-connection">
          <span
            className={`status-dot ${
              signalRConnected ? "status-dot-success" : "status-dot-muted"
            }`}
          />
          <div>
            <strong>Realtime connection</strong>
            <span>{signalRConnected ? "Connected" : "Disconnected"}</span>
          </div>
        </div>

        <div className="sidebar-user">
          <div className="avatar">
            {profile.email?.charAt(0).toUpperCase() ?? "U"}
          </div>
          <div className="sidebar-user-info">
            <strong>{profile.email}</strong>
            <span>{String(profile.role)}</span>
          </div>
          <button
            className="logout-icon-button"
            type="button"
            onClick={handleLogout}
            disabled={loading}
            title="Sign out"
            aria-label="Sign out"
          >
            ↗
          </button>
        </div>
      </aside>

      <section className="main-area">
        <header className="topbar glass-panel">
          <div>
            <span className="eyebrow">WORKSPACE</span>
            <h2>{pageTitle}</h2>
          </div>

          <div className="topbar-actions">
            <div className="connection-pill">
              <span
                className={`status-dot ${
                  signalRConnected ? "status-dot-success" : "status-dot-muted"
                }`}
              />
              <span>
                {signalRConnected ? "Live connection" : "Offline"}
              </span>
            </div>

            <div className="topbar-user">
              <div className="avatar avatar-small">
                {profile.email?.charAt(0).toUpperCase() ?? "U"}
              </div>
              <div>
                <strong>{profile.email}</strong>
                <span>{String(profile.role)}</span>
              </div>
            </div>
          </div>
        </header>

        <div className="content-area">
          {error && (
            <div className="alert alert-error global-alert" role="alert">
              {error}
            </div>
          )}

          {activePage === "tickets" && (
            <section className="content-section">
              <div className="page-intro">
                <div>
                  <span className="eyebrow">SUPPORT MANAGEMENT</span>
                  <h1>
                    {ticketView === "list"
                      ? "Manage your tickets"
                      : ticketView === "create"
                        ? "Create a ticket"
                        : "Ticket details"}
                  </h1>
                  <p>
                    {ticketView === "list"
                      ? "View, track and manage support requests."
                      : ticketView === "create"
                        ? "Create a new support request."
                        : "Review and manage this support request."}
                  </p>
                </div>
              </div>

              <div className="content-panel glass-panel">
                {ticketView === "list" && (
                  <TicketList
                    role={profile.role}
                    onSelectTicket={handleSelectTicket}
                    onCreateTicket={handleCreateTicket}
                    refreshVersion={ticketRefreshVersion}
                  />
                )}

                {ticketView === "detail" && selectedTicketId && (
                  <TicketDetail
                    key={selectedTicketId}
                    ticketId={selectedTicketId}
                    role={profile.role}
                    onBack={handleBackToTickets}
                  />
                )}

                {ticketView === "create" && (
                  <CreateTicketForm
                    onCreated={handleTicketCreated}
                    onCancel={handleBackToTickets}
                  />
                )}
              </div>
            </section>
          )}

          {activePage === "notifications" && (
            <section className="content-section">
              <div className="page-intro">
                <div>
                  <span className="eyebrow">REALTIME UPDATES</span>
                  <h1>Your notifications</h1>
                  <p>
                    Stay up to date with the latest activity in your workspace.
                  </p>
                </div>

                <span className="notification-total">
                  {notifications.length} total
                </span>
              </div>

              <div className="content-panel glass-panel">
                {notifications.length === 0 ? (
                  <div className="empty-state">
                    <div className="empty-state-icon">♧</div>
                    <h3>You're all caught up</h3>
                    <p>New notifications will appear here in real time.</p>
                  </div>
                ) : (
                  <div className="notification-list">
                    {notifications.map((notification, index) => (
                      <article
                        className="notification-card"
                        key={`${notification.createdAtUtc}-${index}`}
                      >
                        <div className="notification-icon">♧</div>
                        <div className="notification-content">
                          <strong>{notification.title}</strong>
                          <p>{notification.message}</p>
                          <span>
                            {new Date(
                              notification.createdAtUtc
                            ).toLocaleString()}
                          </span>
                        </div>
                      </article>
                    ))}
                  </div>
                )}
              </div>
            </section>
          )}
        </div>

        <footer className="app-footer">
          <span>SupportPilot</span>
          <span>Support workspace</span>
        </footer>
      </section>
    </main>
  );
}

export default App;

