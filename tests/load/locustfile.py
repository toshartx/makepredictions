import re
from locust import HttpUser, task, between

class PredictionsUser(HttpUser):
    wait_time = between(1, 3)

    def on_start(self):
        r = self.client.get("/login", name="GET /login")
        token = None
        if r.status_code == 200:
            m = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', r.text)
            if m:
                token = m.group(1)
        data = {"username": "player", "password": "player123", "returnUrl": "/"}
        if token:
            data["__RequestVerificationToken"] = token
        with self.client.post("/auth/login", data=data, allow_redirects=False,
                              name="POST /auth/login", catch_response=True) as resp:
            if resp.status_code not in (301, 302, 303):
                resp.failure(f"Login failed: {resp.status_code}")
            elif "error=" in resp.headers.get("Location", ""):
                resp.failure(f"Login redirect error: {resp.headers.get('Location')}")

    @task(3)
    def tournaments(self): self.client.get("/api/tournaments", name="GET /api/tournaments")
    @task(2)
    def bracket(self): self.client.get("/api/tournaments/1/bracket", name="GET /api/tournaments/1/bracket")
    @task(2)
    def teams(self): self.client.get("/api/teams", name="GET /api/teams")
    @task(1)
    def me(self): self.client.get("/api/me", name="GET /api/me")
    @task(1)
    def profile(self): self.client.get("/profile", name="GET /profile")
    @task(1)
    def home(self): self.client.get("/", name="GET /")