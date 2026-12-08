# ADR-002: Demo hosting — one small EU VPS running Docker Compose

- Status: accepted
- Date: 2026-12-08

## Context

The live demo (SPEC §0 "Delivery", §16 step 3.3) must run `gateway`, `api` (with the FX worker and demo generator as hosted services), PostgreSQL and Redis, serve WebSockets (SignalR), and be **always on**: the demo generator and live updates are the point of the demo, and a cold start of a minute on the first visit ruins it. Users are in Poland, so an EU region is preferred. Budget: a few euros a month. SPEC §11 requires Postgres and Redis on an internal network only.

Prices below were checked on 2026-12-08 from public pricing pages and recent reviews; sources disagreed in places, so they are approximate and must be re-checked at purchase time.

## Options considered

| Option | Always on | Postgres + Redis | WebSockets | EU | Approx. cost / month | Notes |
|---|---|---|---|---|---|---|
| **Hetzner Cloud VPS** (CX23 2 vCPU/4 GB or CAX11 ARM) + Docker Compose | yes | yes, as containers on an internal network | yes | DE/FI | ~€6 + €0.50 IPv4 | Same compose file as local; we own OS patching and hardening |
| Fly.io (Free plan allowance + Managed Postgres Developer) | yes | Postgres managed ($4); Redis as an extra machine | yes | yes (incl. Warsaw) | ~$5–15 | Free plan reintroduced Nov 2026, limited to 3 machines; separate `fly.toml` per app; pricing has changed often |
| Railway (Hobby) | yes | yes, as services | yes | yes | ~$12–22 | Simple UX; usage-based bill is harder to predict |
| Render | free tier sleeps after 15 min; paid ~$7/service | free Postgres expires after 30 days; free Key Value 25 MB | yes | yes | ~$25+ for always-on set | Free tier unsuitable for a live demo |
| Azure Container Apps + Azure Database for PostgreSQL | only with min replicas ≥ 1, which removes the free grant | managed | yes, with ingress caveats | yes | ~$40+ | Most ".NET-native", but far over budget for an always-on demo |

## Decision

Host the demo on **one Hetzner Cloud VPS in an EU location**, running the same `deploy/docker-compose.yml` used locally (step 0.2), with a production override file.

- **Caddy** in front of the gateway terminates TLS with automatic Let's Encrypt certificates and forwards everything (including WebSockets) to the YARP gateway, which keeps routing, security headers, rate limits and size limits (SPEC §7.1, §11).
- Only ports 80/443 (Caddy) and 22 (SSH, key-only) are open in the Hetzner firewall. Postgres and Redis have no published ports.
- **Deployment (CD):** on push to `main`, GitHub Actions builds the images, pushes them to GitHub Container Registry (GHCR), then connects over SSH with a deploy key stored as a GitHub secret and runs `docker compose pull && docker compose up -d`. Migrations run as a separate one-off container before the API starts (AGENTS §5).
- Demo data is re-seeded on start (SPEC F9), so no database backups are needed for the demo.

## Why

- **Cheapest always-on option** that runs all four services, with a fixed, predictable bill.
- **One deployment model everywhere:** the compose file that works on a laptop is the one that runs in production; nothing platform-specific to learn or to keep in sync.
- **Matches the security design:** the internal-only network for Postgres and Redis is a property of our compose file, not of a vendor's settings.

## Consequences

- We are responsible for the host: SSH keys only, firewall, unattended security updates, non-root containers. These go into `docs/deploy.md` and the threat model in step 3.3.
- A single VM is a single point of failure; acceptable for a demo, not for a real customer.
- Needs a domain name (or a free subdomain) for TLS; chosen in step 3.3.
- The owner creates the Hetzner account and pays; Claude never handles payment details.
- If the VPS becomes a burden, Fly.io (Warsaw region, managed TLS) is the fallback; the containers move as they are.
