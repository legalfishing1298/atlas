const $ = (id) => document.getElementById(id);

let state = null;
let currentDetail = null;
let stagedDeposit = null;

/* ---------- plumbing ---------- */

function toast(message, kind = "error") {
  const node = $("toast");
  node.textContent = message;
  node.className = `toast ${kind}`;
  node.hidden = false;
  clearTimeout(toast.timer);
  toast.timer = setTimeout(() => (node.hidden = true), 6000);
}

async function call(method, payload = {}) {
  const response = await fetch("/api/call", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ method, payload }),
  });
  const body = await response.json().catch(() => ({}));
  if (!response.ok || !body.ok) throw new Error(body.error ?? `HTTP ${response.status}`);
  return body.result;
}

function h(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (key === "class") node.className = value;
    else if (key === "text") node.textContent = value;
    else if (key.startsWith("on")) node.addEventListener(key.slice(2), value);
    else node.setAttribute(key, value);
  }
  for (const child of children) {
    if (child === null || child === undefined) continue;
    node.append(child instanceof Node ? child : document.createTextNode(String(child)));
  }
  return node;
}

function row(cells, header = false) {
  const tr = h("tr");
  for (const cell of cells) tr.append(h(header ? "th" : "td", { text: cell }));
  return tr;
}

function table(headers, rows) {
  if (!rows.length) return h("div", { class: "empty", text: "Nothing to show." });
  const node = h("table");
  node.append(row(headers, true));
  for (const cells of rows) node.append(row(cells));
  return node;
}

async function guard(action) {
  try {
    return await action();
  } catch (error) {
    toast(error.message);
    return undefined;
  }
}

/* ---------- navigation ---------- */

for (const button of $("tabs").querySelectorAll("button")) {
  button.addEventListener("click", () => {
    for (const other of $("tabs").querySelectorAll("button")) other.classList.toggle("active", other === button);
    for (const section of document.querySelectorAll("main > section")) {
      section.hidden = section.id !== `tab-${button.dataset.tab}`;
    }
    if (button.dataset.tab === "diagnostics") refreshLog();
  });
}

/* ---------- status ---------- */

function renderStatus() {
  if (!state) return;
  $("status-summary").replaceChildren(
    h("dl", {},
      h("dt", { text: "Protocol" }), h("dd", { text: state.protocolVersion }),
      h("dt", { text: "Environment" }), h("dd", { text: state.development ? "development" : "production" }),
      h("dt", { text: "Boxes" }), h("dd", { text: state.boxes.length }),
      h("dt", { text: "Imported saves" }), h("dd", { text: state.saves.length }),
      h("dt", { text: "Stored Pokémon" }), h("dd", { text: state.storedCount }),
      h("dt", { text: "LivingDex registrations" }), h("dd", { text: state.dexRegistrations.length }),
    ),
  );

  const caps = state.capabilities;
  $("capabilities").replaceChildren(
    table(
      ["Capability", "Enabled"],
      Object.entries(caps).map(([key, value]) => [key, value ? "yes" : "no"]),
    ),
  );

  $("transactions").replaceChildren(
    table(
      ["Operation", "Status", "Source", "Destination", "Prepared", "Detail"],
      state.transactions.map((t) => [
        t.operation,
        t.status,
        `${t.sourceBox}:${t.sourceSlot}`,
        `${t.targetBoxId?.slice(0, 8)}…:${t.targetSlot}`,
        t.preparedAt,
        t.detail ?? "",
      ]),
    ),
  );
}

async function refreshState() {
  const next = await guard(() => call("state"));
  if (!next) return;
  state = next;
  renderStatus();
  renderSaveList();
  renderBoxes();
  renderDepositSaves();
  renderWithdrawOptions();
}

$("refresh-state").addEventListener("click", refreshState);
$("run-audit").addEventListener("click", () =>
  guard(async () => {
    const audit = await call("audit");
    toast(`Audit ${audit.healthy ? "healthy" : "found issues"} — ${audit.checkedSnapshots} snapshots checked`, audit.healthy ? "ok" : "error");
    if (!audit.healthy) $("status-summary").append(h("p", { class: "error", text: audit.findings.join(" · ") }));
  }),
);

/* ---------- import ---------- */

async function fileToBase64(file) {
  const bytes = new Uint8Array(await file.arrayBuffer());
  let binary = "";
  const chunk = 0x8000;
  for (let index = 0; index < bytes.length; index += chunk) {
    binary += String.fromCharCode(...bytes.subarray(index, index + chunk));
  }
  return btoa(binary);
}

function renderReview(review) {
  return h("div", {},
    h("dl", {},
      h("dt", { text: "Game" }), h("dd", { text: `${review.gameName} (${review.game})` }),
      h("dt", { text: "Format" }), h("dd", { text: `${review.format} · ${review.platform}` }),
      h("dt", { text: "Trainer" }), h("dd", { text: review.trainer }),
      h("dt", { text: "Play time" }), h("dd", { text: review.playTime }),
      h("dt", { text: "Boxed" }), h("dd", { text: review.boxed }),
      h("dt", { text: "Boxes" }), h("dd", { text: `${review.boxCount} × ${review.slotsPerBox}` }),
      h("dt", { text: "Hash" }), h("dd", { text: review.hash }),
      h("dt", { text: "Support" }), h("dd", { text: review.supportState }),
      h("dt", { text: "Limitations" }), h("dd", { text: review.limitations }),
    ),
    h("h3", { text: "Box contents" }),
    table(
      ["Box", "Slot", "Species", "Level", "Shiny", "Valid"],
      review.boxes.flatMap((box) =>
        box.pokemon.map((p) => [box.index, p.slot, p.speciesName, p.level, p.shiny ? "yes" : "no", p.checksumValid ? "yes" : "no"]),
      ),
    ),
  );
}

$("inspect-file").addEventListener("click", () =>
  guard(async () => {
    const file = $("import-file").files[0];
    if (!file) throw new Error("Choose a save file first.");
    const bytes = await fileToBase64(file);
    const review = await call("inspect_save", { bytes });
    $("import-result").className = "panel";
    $("import-result").replaceChildren(renderReview(review));
  }),
);

$("import-file-button").addEventListener("click", () =>
  guard(async () => {
    const file = $("import-file").files[0];
    if (!file) throw new Error("Choose a save file first.");
    const name = $("import-name").value.trim() || file.name;
    const bytes = await fileToBase64(file);
    const next = await call("import_save", { name, bytes, filename: file.name });
    state = next;
    renderStatus();
    renderSaveList();
    renderBoxes();
    renderDepositSaves();
    toast("Imported an exact managed copy with an initial backup.", "ok");
  }),
);

$("generate-fixture").addEventListener("click", () =>
  guard(async () => {
    const response = await fetch("/api/fixture", { method: "POST" });
    const body = await response.json();
    if (!response.ok || !body.ok) throw new Error(body.error ?? "Fixture generation failed.");
    const next = await call("import_save", {
      name: "Synthetic Emerald (disposable)",
      bytes: body.bytes,
      filename: body.filename,
    });
    state = next;
    renderStatus();
    renderSaveList();
    renderBoxes();
    renderDepositSaves();
    toast(`Imported ${body.filename} from ${body.path}`, "ok");
  }),
);

/* ---------- saves ---------- */

function renderSaveList() {
  if (!state) return;
  $("save-list").replaceChildren(
    table(
      ["Name", "Game", "Trainer", "Boxed", "Imported", ""],
      state.saves.map((save) => [
        save.name,
        save.game,
        save.trainer,
        save.boxed,
        save.importedAt,
        h("button", { text: "Open", onclick: () => openSave(save.id) }),
      ]),
    ),
  );
}

async function openSave(id) {
  const detail = await guard(() => call("save_detail", { id }));
  if (!detail) return;
  currentDetail = detail;
  $("save-detail").className = "panel";
  $("save-detail").replaceChildren(
    renderReview(detail.review),
    h("h3", { text: "Backups" }),
    table(["Reason", "Hash", "Created", ""], detail.backups.map((b) => [
      b.reason,
      b.hash.slice(0, 12) + "…",
      b.createdAt,
      h("button", {
        text: "Compare",
        onclick: () => compareBackup(id, b.id, detail.review.hash),
      }),
    ])),
  );
  renderDepositSlots();
}

async function compareBackup(saveId, backupId, expectedHash) {
  const result = await guard(() => call("compare_save_backup", { saveId, backupId, expectedHash }));
  if (!result) return;
  $("save-compare").className = "panel";
  $("save-compare").replaceChildren(
    h("p", { text: `${result.slots.length} slot(s) differ.` }),
    table(["Box", "Slot", "Before", "After"], result.slots.map((s) => [
      s.box,
      s.slot,
      s.before ? `${s.before.speciesName} L${s.before.level}` : "empty",
      s.after ? `${s.after.speciesName} L${s.after.level}` : "empty",
    ])),
  );
}

/* ---------- boxes ---------- */

function renderBoxes() {
  if (!state) return;
  $("box-list").replaceChildren(
    table(
      ["Box", "Count", ""],
      state.boxes.map((box) => [
        box.name,
        box.count,
        h("span", {},
          h("button", { text: "Rename", onclick: () => renameBox(box) }),
          " ",
          h("button", { text: "Delete", onclick: () => deleteBox(box) }),
        ),
      ]),
    ),
  );

  $("stored-list").replaceChildren(
    table(
      ["Species", "Level", "Shiny", "Origin", "Box", "Slot", "Fav", "Locked", ""],
      state.storedPokemon.map((p) => [
        p.speciesName,
        p.level,
        p.shiny ? "yes" : "no",
        p.originGame,
        p.boxId.slice(0, 8) + "…",
        p.slot,
        p.favorite ? "yes" : "no",
        p.locked ? "yes" : "no",
        h("span", {},
          h("button", { text: p.favorite ? "Unfavorite" : "Favorite", onclick: () => setFlags(p, !p.favorite, !!p.locked) }),
          " ",
          h("button", { text: p.locked ? "Unlock" : "Lock", onclick: () => setFlags(p, !!p.favorite, !p.locked) }),
          " ",
          h("button", { text: "Move…", onclick: () => movePokemon(p) }),
        ),
      ]),
    ),
  );
}

$("create-box").addEventListener("click", () =>
  guard(async () => {
    const name = $("new-box-name").value.trim();
    if (!name) throw new Error("Enter a box name.");
    state = await call("create_box", { name });
    $("new-box-name").value = "";
    renderStatus();
    renderBoxes();
    renderDepositSaves();
  }),
);

async function renameBox(box) {
  const name = prompt("New name", box.name);
  if (!name) return;
  const next = await guard(() => call("rename_box", { id: box.id, name }));
  if (!next) return;
  state = next;
  renderBoxes();
}

async function deleteBox(box) {
  if (!confirm(`Delete empty box "${box.name}"?`)) return;
  const next = await guard(() => call("delete_box", { id: box.id }));
  if (!next) return;
  state = next;
  renderBoxes();
}

async function setFlags(pokemon, favorite, locked) {
  const next = await guard(() => call("set_pokemon_flags", { id: pokemon.id, favorite, locked }));
  if (!next) return;
  state = next;
  renderStatus();
  renderBoxes();
}

async function movePokemon(pokemon) {
  const boxId = prompt("Destination box id (see Boxes table)", state.boxes[0]?.id ?? "");
  if (!boxId) return;
  const slot = Number(prompt("Destination slot (0-29)", "0"));
  if (!Number.isInteger(slot)) return;
  const next = await guard(() => call("move_pokemon", { id: pokemon.id, boxId, slot }));
  if (!next) return;
  state = next;
  renderStatus();
  renderBoxes();
}

$("export-collection").addEventListener("click", () =>
  guard(async () => {
    const response = await fetch("/api/export-collection", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({}),
    });
    const body = await response.json();
    if (!response.ok || !body.ok) throw new Error(body.error ?? "Export failed");
    toast(`Wrote ${body.result.sha256.slice(0, 12)}… to ${body.path}`, "ok");
  }),
);

/* ---------- deposit ---------- */

function renderDepositSaves() {
  if (!state) return;
  const select = $("deposit-save");
  const previous = select.value;
  select.replaceChildren(h("option", { value: "", text: "Select a save…" }));
  for (const save of state.saves) select.append(h("option", { value: save.id, text: `${save.name} (${save.game})` }));
  if (previous) select.value = previous;

  const target = $("deposit-target-box");
  const targetPrevious = target.value;
  target.replaceChildren();
  for (const box of state.boxes) target.append(h("option", { value: box.id, text: `${box.name} (${box.count}/30)` }));
  if (targetPrevious) target.value = targetPrevious;
}

function renderDepositSlots() {
  const sourceBox = $("deposit-source-box");
  const slotSelect = $("deposit-source-slot");
  if (!currentDetail) {
    sourceBox.replaceChildren();
    slotSelect.replaceChildren();
    return;
  }
  sourceBox.replaceChildren(
    ...currentDetail.review.boxes.map((box) => h("option", { value: box.index, text: `${box.name} (${box.pokemon.length})` })),
  );
  fillSlots();
}

function fillSlots() {
  const boxIndex = Number($("deposit-source-box").value);
  const box = currentDetail?.review.boxes.find((b) => b.index === boxIndex);
  const slotSelect = $("deposit-source-slot");
  slotSelect.replaceChildren();
  if (!box) return;
  for (const p of box.pokemon) {
    slotSelect.append(h("option", { value: p.slot, text: `Slot ${p.slot}: ${p.speciesName} L${p.level}${p.shiny ? " ★" : ""}` }));
  }
  if (!box.pokemon.length) slotSelect.append(h("option", { value: "", text: "No boxed Pokémon in this box" }));
}

$("deposit-source-box").addEventListener("change", fillSlots);

$("deposit-save").addEventListener("change", () =>
  guard(async () => {
    const id = $("deposit-save").value;
    if (!id) return;
    const detail = await call("save_detail", { id });
    currentDetail = detail;
    renderDepositSlots();
  }),
);

$("preview-deposit").addEventListener("click", () =>
  guard(async () => {
    const saveId = $("deposit-save").value;
    const slotValue = $("deposit-source-slot").value;
    if (!saveId) throw new Error("Choose a source save.");
    if (slotValue === "") throw new Error("Choose a source slot.");
    const preview = await call("preview_deposit", {
      saveId,
      sourceBox: Number($("deposit-source-box").value),
      sourceSlot: Number(slotValue),
      boxId: $("deposit-target-box").value,
      slot: Number($("deposit-target-slot").value),
      expectedHash: currentDetail.review.hash,
    });
    stagedDeposit = preview;
    $("deposit-preview").className = "panel";
    $("deposit-preview").replaceChildren(
      h("dl", {},
        h("dt", { text: "Pokémon" }), h("dd", { text: `${preview.pokemon.speciesName} L${preview.pokemon.level}` }),
        h("dt", { text: "Source" }), h("dd", { text: `box ${preview.sourceBox}, slot ${preview.sourceSlot}` }),
        h("dt", { text: "Destination" }), h("dd", { text: `${preview.boxName}, slot ${preview.slot}` }),
        h("dt", { text: "Resulting hash" }), h("dd", { text: preview.resultHash }),
        h("dt", { text: "Warning" }), h("dd", { text: preview.warning }),
      ),
      h("button", { class: "primary", text: "Apply deposit", onclick: applyDeposit }),
    );
  }),
);

async function applyDeposit() {
  if (!stagedDeposit) return;
  const plan = stagedDeposit;
  const next = await guard(() => call("deposit_pokemon", plan));
  if (!next) return;
  state = next;
  stagedDeposit = null;
  $("deposit-preview").className = "panel empty";
  $("deposit-preview").textContent = "Deposit committed. The managed save and Atlas box were updated together.";
  renderStatus();
  renderBoxes();
  renderDepositSaves();
  toast("Deposit committed.", "ok");
}

/* ---------- withdraw ---------- */

let withdrawDetail = null;
let stagedWithdraw = null;

function renderWithdrawOptions() {
  if (!state) return;
  const pokemon = $("withdraw-pokemon");
  const previous = pokemon.value;
  pokemon.replaceChildren(h("option", { value: "", text: "Select a stored Pokémon…" }));
  for (const p of state.storedPokemon) {
    pokemon.append(h("option", {
      value: p.id,
      text: `${p.speciesName} L${p.level}${p.shiny ? " ★" : ""} — box ${p.boxId.slice(0, 8)}… slot ${p.slot}`,
    }));
  }
  if (previous) pokemon.value = previous;

  const save = $("withdraw-save");
  const previousSave = save.value;
  save.replaceChildren(h("option", { value: "", text: "Select a save…" }));
  for (const s of state.saves) save.append(h("option", { value: s.id, text: `${s.name} (${s.game})` }));
  if (previousSave) save.value = previousSave;
}

async function loadWithdrawBoxes() {
  const id = $("withdraw-save").value;
  const boxSelect = $("withdraw-target-box");
  if (!id) {
    withdrawDetail = null;
    boxSelect.replaceChildren();
    return;
  }
  withdrawDetail = await guard(() => call("save_detail", { id }));
  if (!withdrawDetail) return;
  boxSelect.replaceChildren(
    ...withdrawDetail.review.boxes.map((box) => h("option", { value: box.index, text: `${box.name} (${box.pokemon.length})` })),
  );
}

$("withdraw-save").addEventListener("change", loadWithdrawBoxes);

$("preview-withdraw").addEventListener("click", () =>
  guard(async () => {
    const pokemonId = $("withdraw-pokemon").value;
    const saveId = $("withdraw-save").value;
    if (!pokemonId) throw new Error("Choose a stored Pokémon.");
    if (!saveId) throw new Error("Choose a destination save.");
    if (!withdrawDetail) await loadWithdrawBoxes();
    if (!withdrawDetail) throw new Error("Reload the destination save.");
    const plan = await call("preview_withdraw", {
      pokemonId,
      saveId,
      targetBox: Number($("withdraw-target-box").value),
      targetSlot: Number($("withdraw-target-slot").value),
      expectedHash: withdrawDetail.review.hash,
    });
    stagedWithdraw = plan;
    $("withdraw-preview").className = "panel";
    $("withdraw-preview").replaceChildren(
      h("dl", {},
        h("dt", { text: "Pokémon" }), h("dd", { text: `${plan.pokemon.speciesName} L${plan.pokemon.level}` }),
        h("dt", { text: "From Atlas" }), h("dd", { text: `box ${plan.atlasBoxId.slice(0, 8)}… slot ${plan.atlasSlot}` }),
        h("dt", { text: "To save" }), h("dd", { text: `box ${plan.targetBox}, slot ${plan.targetSlot}` }),
        h("dt", { text: "Resulting hash" }), h("dd", { text: plan.resultHash }),
        h("dt", { text: "Warning" }), h("dd", { text: plan.warning }),
      ),
      h("button", { class: "primary", text: "Apply withdrawal", onclick: applyWithdrawal }),
    );
  }),
);

async function applyWithdrawal() {
  if (!stagedWithdraw) return;
  const plan = stagedWithdraw;
  const next = await guard(() => call("withdraw_pokemon", plan));
  if (!next) return;
  state = next;
  stagedWithdraw = null;
  $("withdraw-preview").className = "panel empty";
  $("withdraw-preview").textContent = "Withdrawal committed. The managed save and Atlas storage were updated together.";
  renderStatus();
  renderBoxes();
  renderDepositSaves();
  renderWithdrawOptions();
  toast("Withdrawal committed.", "ok");
}

/* ---------- diagnostics ---------- */

async function refreshLog() {
  const response = await fetch("/api/log");
  const body = await response.json();
  $("log-entries").replaceChildren(
    table(
      ["Time", "Method", "Result", "ms", "Error"],
      body.entries.map((entry) => [
        entry.at,
        entry.method ?? "",
        entry.ok ? "ok" : "error",
        entry.ms ?? "",
        entry.error ?? "",
      ]),
    ),
  );
}

$("refresh-log").addEventListener("click", refreshLog);
$("clear-log").addEventListener("click", async () => {
  await fetch("/api/reset-log", { method: "POST" });
  refreshLog();
});

/* ---------- boot ---------- */

(async () => {
  const health = await fetch("/api/health").then((r) => r.json()).catch(() => null);
  $("conn").textContent = health ? `connected · ${health.sidecar}` : "backend unavailable";
  $("conn").className = `conn ${health ? "ok" : "error"}`;
  await refreshState();
})();
