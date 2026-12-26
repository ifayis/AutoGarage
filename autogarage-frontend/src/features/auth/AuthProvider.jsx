import { useCallback, useEffect, useState } from "react";
import AuthContext from "./AuthContext";
import { loginUser } from "./authService";
import { setAccessToken } from "../../services/api";

function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [sessionExpired, setSessionExpired] = useState(false);

  const logout = useCallback(() => {
    setAccessToken(null);
    setUser(null);
    setSessionExpired(false);
  }, []);

  const expireSession = useCallback(() => {
    setAccessToken(null);
    setUser(null);
    setSessionExpired(true);
  }, []);

  async function login(credentials) {
    const data = await loginUser(credentials);

    if (Date.parse(data.expiresAt) <= Date.now()) {
      throw new Error("The authentication token has expired.");
    }

    setAccessToken(data.accessToken);

    setUser({
      username: data.username,
      displayName: data.displayName,
      expiresAt: data.expiresAt,
    });

    setSessionExpired(false);
  }

  useEffect(() => {
    window.addEventListener("auth:expired", expireSession);

    return () => {
      window.removeEventListener("auth:expired", expireSession);
    };
  }, [expireSession]);

  useEffect(() => {
    if (!user) return;

    const remainingTime =
      Date.parse(user.expiresAt) - Date.now();

    if (remainingTime <= 0) {
      expireSession();
      return;
    }

    const timer = setTimeout(expireSession, remainingTime);

    return () => clearTimeout(timer);
  }, [user, expireSession]);

  return (
    <AuthContext.Provider
      value={{
        user,
        login,
        logout,
        sessionExpired,
        isAuthenticated: Boolean(user),
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export default AuthProvider;