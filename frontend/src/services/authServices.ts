const AUTH_URL = "http://localhost:5168/api/auth";

export type UserRole =
  | "developer"
  | "admin"
  | "officer"
  | "sells";

export interface AuthUser {
  id: number;
  username: string;
  role: UserRole;
  fullName: string;
}

// Authenticate a user
export async function login(
  username: string,
  password: string
): Promise<AuthUser> {
  const response = await fetch(`${AUTH_URL}/login`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    credentials: "include",
    body: JSON.stringify({
      username,
      password,
    }),
  });

  if (response.status === 401) {
    throw new Error("Invalid username or password.");
  }

  if (!response.ok) {
    throw new Error("Unable to log in. Please try again.");
  }

  return response.json();
}

// Retrieve the currently authenticated user
export async function getCurrentUser(): Promise<AuthUser | null> {
  const response = await fetch(`${AUTH_URL}/me`, {
    method: "GET",
    credentials: "include",
  });

  if (response.status === 401) {
    return null;
  }

  if (!response.ok) {
    throw new Error("Unable to retrieve user session.");
  }

  return response.json();
}

// End the current user's session
export async function logout(): Promise<void> {
  const response = await fetch(`${AUTH_URL}/logout`, {
    method: "POST",
    credentials: "include",
  });

  if (!response.ok && response.status !== 401) {
    throw new Error("Unable to log out.");
  }
}