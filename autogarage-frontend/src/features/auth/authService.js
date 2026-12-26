import api from "../../services/api";

export async function loginUser(credentials) {
  const response = await api.post("/auth/login", {
    username: credentials.username.trim(),
    password: credentials.password,
  });

  const data = response.data;

  if (
    typeof data?.accessToken !== "string" ||
    !data.accessToken.trim() ||
    !data.username ||
    !Number.isFinite(Date.parse(data.expiresAt))
  ) {
    throw new Error("Invalid authentication response.");
  }

  return data;
}