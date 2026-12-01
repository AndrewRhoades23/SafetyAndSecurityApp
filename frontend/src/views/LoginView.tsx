import { useState, type FormEvent } from "react";
import { login, type AuthUser } from "../services/authServices";
import "./LoginView.css";

interface LoginViewProps {
  onLogin: (user: AuthUser) => void;
}

export default function LoginView({ onLogin }: LoginViewProps) {
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  async function handleSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();

    if (loading) return;

    setError("");

    if (!username.trim() || !password) {
      setError("Please enter your username and password.");
      return;
    }

    setLoading(true);

    try {
      const user = await login(username.trim(), password);

      onLogin(user);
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

  return (
    <div className="login-page">
      <header className="login-header">
        <div className="login-header-logo">TMS</div>

        <div>
          <div className="login-header-title">
            Traffic Management System
          </div>

          <div className="login-header-subtitle">
            SBU Safety &amp; Security
          </div>
        </div>
      </header>

      <main className="login-main">
        <div className="login-card">
          <div className="login-logo">TMS</div>

          <h1>Welcome Back</h1>

          <p className="login-subtitle">
            Sign in to access your assigned portal.
          </p>

          <form onSubmit={handleSubmit}>
            <div className="login-field">
              <label htmlFor="username">USERNAME</label>

              <input
                id="username"
                type="text"
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                placeholder="Enter your username"
                autoComplete="username"
                disabled={loading}
                required
              />
            </div>

            <div className="login-field">
              <label htmlFor="password">PASSWORD</label>

              <div className="login-password-wrapper">
                <input
                  id="password"
                  type={showPassword ? "text" : "password"}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="Enter your password"
                  autoComplete="current-password"
                  disabled={loading}
                  required
                />

                <button
                  type="button"
                  className="login-password-toggle"
                  onClick={() => setShowPassword((v) => !v)}
                  disabled={loading}
                  aria-label={
                    showPassword ? "Hide password" : "Show password"
                  }
                >
                  {showPassword ? "Hide" : "Show"}
                </button>
              </div>
            </div>

            {error && (
              <div className="login-error" role="alert">
                {error}
              </div>
            )}

            <button
              type="submit"
              className="login-submit"
              disabled={loading}
            >
              {loading ? "Signing In..." : "Sign In"}
            </button>
          </form>

          <div className="login-notice">
            Authorized personnel only
          </div>
        </div>

        <footer className="login-footer">
          Southwest Baptist University · Safety &amp; Security
        </footer>
      </main>
    </div>
  );
}