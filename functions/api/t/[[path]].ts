// Play telemetry ingest: POST /api/t (a batch of events) and POST /api/t/forget (delete an install id's events).
// All the rules live in functions-lib/telemetry-ingest.mjs (tested with node --test). Storage: a D1 database bound as
// SIGIL_TELEMETRY (owner action after v1, docs/sigilbound/design/ANALYTICS_AND_PLAYTEST.md 8.1). Until it is bound this
// answers 503 and stores nothing. Optional SB_TELEMETRY_KEY (a Pages secret) must match the x-sb-key header.
// No IP address, user agent, country or other header is read: only the body and the optional key.
import { handle } from "../../../functions-lib/telemetry-ingest.mjs";

interface Env {
  SIGIL_TELEMETRY?: D1Database;
  SB_TELEMETRY_KEY?: string;
}

export const onRequest: PagesFunction<Env> = async ({ request, env, params }) => {
  const rest = Array.isArray(params.path) ? params.path.join("/") : (params.path as string | undefined) ?? "";
  const text = request.method === "POST" ? await request.text() : "";
  const out = await handle(
    { method: request.method, path: rest ? "/" + rest : "/", key: request.headers.get("x-sb-key"), text },
    env.SIGIL_TELEMETRY ?? null,
    env,
    Math.floor(Date.now() / 1000),
  );
  return new Response(out.body, { status: out.status, headers: { "content-type": "application/json", "cache-control": "no-store" } });
};
