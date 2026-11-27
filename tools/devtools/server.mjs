// Atlas DevTools — development-only bridge to the real Atlas.Sidecar.
//
// This is an engineering harness, not the production interface. It exists so
// backend features can be exercised without touching apps/desktop. It is
// deliberately dependency-free and isolated under tools/devtools so the whole
// directory can be deleted without affecting Atlas.
//
// The bridge does not reimplement any Atlas logic. Every call spawns the real
// sidecar process with the same protocol the Tauri shell uses (one JSON line
// in, one JSON line out) and returns its result unchanged.

import { spawn, spawnSync } from "node:child_process";
import { appendFileSync, existsSync, mkdirSync, readFileSync, statSync } from "node:fs";
import { createServer } from "node:http";
import { extname, join, normalize, resolve, sep } from "node:path";

const root = resolve(import.meta.dirname, "../..");
const publicDir = join(import.meta.dirname, "public");
const dataDir = resolve(process.env.ATLAS_DEVTOOLS_DATA ?? join(root, ".local/devtools"));
const exportDir = join(dataDir, "exports");
const port = Number(process.env.ATLAS_DEVTOOLS_PORT ?? 4319);
const logFile = join(dataDir, "devtools.log");

mkdirSync(dataDir, { recursive: true });
mkdirSync(exportDir, { recursive: true });

const bundled = join(root, "apps/desktop/src-tauri/sidecar/Atlas.Sidecar");
const dll = join(root, "services/Atlas.Sidecar/bin/Debug/net11.0/Atlas.Sidecar.dll");

const recent = [];
function log(entry) {
  const line = { at: new Date().toISOString(), ...entry };
  recent.push(line);
  if (recent.length > 300) recent.shift();
  try {
    appendFileSync(logFile, JSON.stringify(line) + "\n");
  } catch {
    // Diagnostics must never break a backend call.
  }
}

function sidecarSpec() {
  // A stale bundled binary silently shadows newer source. Prefer whichever
  // artifact was built most recently, and say which one was chosen.
  const candidates = [];
  if (existsSync(bundled)) {
    candidates.push({ command: bundled, args: [], kind: "bundled", built: statSync(bundled).mtimeMs });
  }
  if (existsSync(dll)) {
    candidates.push({ command: "dotnet", args: [dll], kind: "debug-dll", built: statSync(dll).mtimeMs });
  }
  if (!candidates.length) {
    throw new Error("Sidecar is not built. Run `npm run sidecar` in the Atlas root, then retry.");
  }
  candidates.sort((a, b) => b.built - a.built);
  return candidates[0];
}

function callSidecar(method, payload) {
  return new Promise((resolvePromise, reject) => {
    let spec;
    try {
      spec = sidecarSpec();
    } catch (error) {
      return reject(error);
    }
    const started = Date.now();
    const child = spawn(spec.command, spec.args, {
      env: {
        ...process.env,
        ATLAS_DATA_DIR: dataDir,
        ATLAS_ENVIRONMENT: "development",
        DOTNET_BUNDLE_EXTRACT_BASE_DIR: join(dataDir, "runtime"),
      },
      stdio: ["pipe", "pipe", "pipe"],
    });
    let stdout = "";
    let stderr = "";
    const timer = setTimeout(() => {
      child.kill("SIGKILL");
      reject(new Error(`Sidecar exceeded the 60s limit for "${method}".`));
    }, 60_000);
    child.stdout.on("data", (chunk) => (stdout += chunk));
    child.stderr.on("data", (chunk) => (stderr += chunk));
    child.on("error", (error) => {
      clearTimeout(timer);
      reject(error);
    });
    child.on("close", (code) => {
      clearTimeout(timer);
      const first = stdout.trim().split("\n")[0];
      if (!first) {
        log({ method, ms: Date.now() - started, ok: false, error: `no output (exit ${code})` });
        return reject(new Error(`Sidecar produced no output (exit ${code}). ${stderr.trim()}`));
      }
      let parsed;
      try {
        parsed = JSON.parse(first);
      } catch {
        log({ method, ms: Date.now() - started, ok: false, error: "unparseable output" });
        return reject(new Error(`Sidecar returned invalid JSON: ${first.slice(0, 200)}`));
      }
      if (!parsed.ok) {
        log({ method, ms: Date.now() - started, ok: false, error: parsed.error });
        return reject(new Error(parsed.error ?? "Sidecar reported an unspecified error."));
      }
      log({ method, ms: Date.now() - started, ok: true });
      resolvePromise(parsed.result);
    });
    child.stdin.end(JSON.stringify({ version: 1, method, payload }) + "\n");
  });
}

const mime = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".svg": "image/svg+xml",
};

function send(response, status, body, type = "application/json; charset=utf-8") {
  response.writeHead(status, { "content-type": type, "cache-control": "no-store" });
  response.end(body);
}

function readBody(request) {
  return new Promise((resolvePromise, reject) => {
    let size = 0;
    const chunks = [];
    request.on("data", (chunk) => {
      size += chunk.length;
      if (size > 26_000_000) {
        reject(new Error("Request exceeds the DevTools size limit."));
        request.destroy();
        return;
      }
      chunks.push(chunk);
    });
    request.on("end", () => resolvePromise(Buffer.concat(chunks).toString("utf8")));
    request.on("error", reject);
  });
}

function insideExportDir(candidate) {
  const full = resolve(candidate);
  return full.startsWith(exportDir + sep) && !full.includes("\0");
}

const server = createServer(async (request, response) => {
  const url = new URL(request.url ?? "/", `http://127.0.0.1:${port}`);

  try {
    if (url.pathname === "/api/health" && request.method === "GET") {
      const spec = sidecarSpec();
      return send(response, 200, JSON.stringify({
        ok: true,
        dataDir,
        sidecar: spec.kind,
        port,
      }));
    }

    if (url.pathname === "/api/call" && request.method === "POST") {
      const body = JSON.parse(await readBody(request));
      if (typeof body.method !== "string") return send(response, 400, JSON.stringify({ error: "method is required" }));
      const result = await callSidecar(body.method, body.payload ?? {});
      return send(response, 200, JSON.stringify({ ok: true, result }));
    }

    // export_collection writes a file, so the path is generated here rather
    // than accepted from the browser. The sidecar still performs the write.
    if (url.pathname === "/api/export-collection" && request.method === "POST") {
      const body = JSON.parse(await readBody(request));
      const stamp = new Date().toISOString().replace(/[:.]/g, "-");
      const requested = typeof body.filename === "string" ? body.filename : `atlas-${stamp}.atlas`;
      const safe = requested.replace(/[^A-Za-z0-9._-]/g, "_").slice(0, 120);
      const target = join(exportDir, safe.endsWith(".atlas") ? safe : `${safe}.atlas`);
      if (!insideExportDir(target)) return send(response, 400, JSON.stringify({ error: "Refusing to write outside the export directory." }));
      const result = await callSidecar("export_collection", { path: target });
      return send(response, 200, JSON.stringify({ ok: true, result, path: target }));
    }

    // Synthetic Emerald fixture. Generation stays in the test assembly, exactly
    // as the IPC test does; DevTools only asks it to write a disposable file.
    if (url.pathname === "/api/fixture" && request.method === "POST") {
      const fixtures = join(dataDir, "fixtures");
      mkdirSync(fixtures, { recursive: true });
      const target = join(fixtures, "synthetic-emerald.sav");
      const run = spawnSync(
        "dotnet",
        ["test", "tests/Atlas.Sidecar.Tests", "--no-restore", "--filter", "FullyQualifiedName~ReaderNeverExposesParty"],
        {
          cwd: root,
          env: {
            ...process.env,
            ATLAS_ENVIRONMENT: "development",
            ATLAS_DATA_DIR: join(dataDir, "fixture-collection"),
            ATLAS_TEST_FIXTURE_OUTPUT: target,
          },
          encoding: "utf8",
          timeout: 180_000,
        },
      );
      if (run.status !== 0) throw new Error(`Fixture generation failed: ${(run.stderr || run.stdout || "").slice(-400)}`);
      if (!existsSync(target)) throw new Error("Fixture test ran but produced no file.");
      log({ method: "fixture", ok: true, error: null });
      return send(response, 200, JSON.stringify({
        ok: true,
        path: target,
        filename: "synthetic-emerald.sav",
        bytes: readFileSync(target).toString("base64"),
      }));
    }

    if (url.pathname === "/api/log" && request.method === "GET") {
      return send(response, 200, JSON.stringify({ entries: recent.slice(-200) }));
    }

    if (url.pathname === "/api/reset-log" && request.method === "POST") {
      recent.length = 0;
      return send(response, 200, JSON.stringify({ ok: true }));
    }

    // Static files.
    const relative = url.pathname === "/" ? "index.html" : url.pathname.slice(1);
    const file = normalize(join(publicDir, relative));
    if (!file.startsWith(publicDir + sep)) return send(response, 403, "Forbidden", "text/plain");
    if (!existsSync(file)) return send(response, 404, "Not found", "text/plain");
    return send(response, 200, readFileSync(file), mime[extname(file)] ?? "application/octet-stream");
  } catch (error) {
    log({ method: url.pathname, ok: false, error: error.message });
    return send(response, 500, JSON.stringify({ error: error.message }));
  }
});

server.listen(port, "127.0.0.1", () => {
  const spec = sidecarSpec();
  console.log(`Atlas DevTools  http://127.0.0.1:${port}`);
  console.log(`  data dir : ${dataDir}`);
  console.log(`  sidecar  : ${spec.kind} (${spec.command})`);
});
