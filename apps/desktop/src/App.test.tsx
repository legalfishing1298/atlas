import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";
import {
  exportCollectionBackup,
  request,
  validBoxName,
  type Collection,
} from "./api";
vi.mock("./api", async (importOriginal) => ({
  ...(await importOriginal<typeof import("./api")>()),
  request: vi.fn(),
  prepareSaveImport: vi.fn(),
  exportCollectionBackup: vi.fn(),
}));
const empty: Collection = {
  protocolVersion: 1,
  development: true,
  boxes: [{ id: "box-1", name: "Box 1", position: 0, count: 0 }],
  saves: [],
  compatibility: [],
  storedCount: 0,
  storedPokemon: [],
  dexRegistrations: [],
  transactions: [],
  withdrawals: [],
  preferences: {
    theme: "light",
    density: "comfortable",
    spriteSize: "medium",
    performanceMode: "balanced",
  },
  capabilities: {
    saveInspection: true,
    storage: true,
    recovery: true,
    nativeWrites: false,
    transfers: false,
    cloud: false,
  },
};
beforeEach(() => vi.mocked(request).mockResolvedValue(structuredClone(empty)));
afterEach(() => {
  cleanup();
  vi.clearAllMocks();
});
describe("empty collection safety", () => {
  it("provides workflow navigation and 30 empty slots", async () => {
    render(<App />);
    await screen.findByText("A home for every journey.");
    expect(document.querySelectorAll("nav button")).toHaveLength(6);
    expect(screen.getAllByRole("button", { name: /Empty slot/ })).toHaveLength(
      30,
    );
    expect(screen.queryByText("Umbreon")).not.toBeInTheDocument();
  });
  it("keeps transfers disabled", async () => {
    render(<App />);
    await screen.findByText("A home for every journey.");
    fireEvent.click(screen.getByRole("button", { name: "Transfers" }));
    expect(
      screen.getByRole("button", { name: "Apply Transfers" }),
    ).toBeDisabled();
    expect(request).toHaveBeenCalledTimes(1);
  });
  it("audits only on request and shows actual result", async () => {
    render(<App />);
    await screen.findByText("A home for every journey.");
    fireEvent.click(screen.getByRole("button", { name: "Settings" }));
    expect(request).toHaveBeenCalledTimes(1);
    vi.mocked(request).mockResolvedValueOnce({
      healthy: false,
      findings: ["Missing snapshot"],
      checkedSnapshots: 2,
      checkedAt: "2026-11-25T12:00:00Z",
    });
    fireEvent.click(screen.getByRole("button", { name: "Run audit" }));
    await screen.findByText("Missing snapshot");
    expect(request).toHaveBeenLastCalledWith("audit");
  });
  it("shows service failure without inventing collection data", async () => {
    vi.mocked(request).mockRejectedValueOnce(new Error("Service unavailable"));
    render(<App />);
    await screen.findByRole("alert");
    expect(screen.getByText("Service unavailable")).toBeInTheDocument();
    expect(
      screen.queryAllByRole("button", { name: /Empty slot/ }),
    ).toHaveLength(0);
  });
  it("persists theme through the backend", async () => {
    render(<App />);
    await screen.findByText("A home for every journey.");
    fireEvent.click(screen.getByRole("button", { name: "Settings" }));
    vi.mocked(request).mockResolvedValueOnce({
      ...empty,
      preferences: { ...empty.preferences, theme: "dark" },
    });
    fireEvent.change(screen.getByLabelText("Theme"), {
      target: { value: "dark" },
    });
    await waitFor(() =>
      expect(document.documentElement.dataset.theme).toBe("dark"),
    );
    expect(request).toHaveBeenLastCalledWith("preferences", {
      key: "theme",
      value: "dark",
    });
  });
  it("exports a verified collection backup from Settings", async () => {
    vi.mocked(exportCollectionBackup).mockResolvedValue({
      filename: "Atlas Backup.atlas",
      bytes: 4096,
      sha256: "abc",
      createdAt: "2026-11-26T12:00:00Z",
    });
    render(<App />);
    await screen.findByText("A home for every journey.");
    fireEvent.click(screen.getByRole("button", { name: "Settings" }));
    fireEvent.click(screen.getByRole("button", { name: "Export backup…" }));
    expect(
      await screen.findByText("Verified backup exported · Atlas Backup.atlas"),
    ).toBeInTheDocument();
    expect(exportCollectionBackup).toHaveBeenCalledOnce();
  });
});
it("rejects empty, too-long, and control-character box names", () => {
  for (const value of [" ", "a".repeat(61), "bad\nname"])
    expect(validBoxName(value)).toBe(false);
  expect(validBoxName(" Johto ")).toBe(true);
});

it("shows game, trainer and boxed count for each imported save", async () => {
  vi.mocked(request).mockResolvedValueOnce({
    ...empty,
    saves: [
      {
        id: "save-1",
        name: "Paldea",
        game: "scarlet",
        trainer: "Atlas",
        hash: "abc",
        boxed: 12,
        importedAt: "2026-11-25T12:00:00Z",
      },
    ],
    compatibility: [
      {
        id: "scarlet",
        name: "Pokémon Scarlet",
        platform: "Nintendo Switch",
        format: "SAV9SV",
        detection: "parser-enabled",
        read: "parser-enabled-read-only",
        nativeWrite: "disabled",
        transfer: "disabled",
        gameplay: "not-tested",
        evidence: "",
        limitations: "",
      },
    ],
  });
  render(<App />);
  await screen.findByText("A home for every journey.");
  fireEvent.click(screen.getByRole("button", { name: "Games" }));
  const row = screen.getByRole("button", { name: /Paldea/ });
  expect(row).toHaveTextContent("Pokémon Scarlet");
  expect(row).toHaveTextContent("Atlas");
  expect(row).toHaveTextContent("12 boxed");
});

it("renders occupied Atlas storage and moves a stored Pokémon", async () => {
  const stored = {
    id: "pokemon-1",
    boxId: "box-1",
    slot: 3,
    species: 133,
    speciesName: "Eevee",
    nickname: "KEEPER",
    level: 12,
    form: 0,
    shiny: false,
    gender: 1,
    isEgg: false,
    checksumValid: true,
    sourceSaveId: "save-1",
    sourceSaveName: "Hoenn",
    sourceBox: 0,
    sourceSlot: 4,
    originGame: "emerald",
    nativeFormat: "SAV3E",
    depositedAt: "2026-11-25T12:00:00Z",
    favorite: 0,
    locked: 0,
  };
  const populated = {
    ...empty,
    storedCount: 1,
    storedPokemon: [stored],
    boxes: [{ ...empty.boxes[0], count: 1 }],
  };
  vi.mocked(request)
    .mockResolvedValueOnce(populated)
    .mockResolvedValueOnce({
      ...populated,
      storedPokemon: [{ ...stored, slot: 7 }],
    });
  render(<App />);
  fireEvent.click(
    await screen.findByRole("button", { name: "Eevee, Atlas slot 4" }),
  );
  expect(screen.getByText("KEEPER")).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: /Move to another slot/ }));
  fireEvent.change(screen.getByLabelText("Slot"), { target: { value: "7" } });
  fireEvent.click(screen.getByRole("button", { name: "Move" }));
  await waitFor(() =>
    expect(request).toHaveBeenLastCalledWith("move_pokemon", {
      id: "pokemon-1",
      boxId: "box-1",
      slot: 7,
    }),
  );
});

it("persists favorites and protection while preventing protected moves", async () => {
  const stored = {
    id: "pokemon-1",
    boxId: "box-1",
    slot: 0,
    species: 52,
    speciesName: "Meowth",
    nickname: "MAUZI",
    level: 26,
    form: 0,
    shiny: false,
    gender: 0,
    isEgg: false,
    checksumValid: true,
    sourceSaveId: "save-1",
    sourceSaveName: "Paldea",
    sourceBox: 0,
    sourceSlot: 0,
    originGame: "scarlet",
    nativeFormat: "SAV9SV",
    depositedAt: "2026-11-25T12:00:00Z",
    favorite: 0,
    locked: 0,
  };
  const populated = {
    ...empty,
    storedCount: 1,
    storedPokemon: [stored],
    boxes: [{ ...empty.boxes[0], count: 1 }],
  };
  vi.mocked(request)
    .mockResolvedValueOnce(populated)
    .mockResolvedValueOnce({
      ...populated,
      storedPokemon: [{ ...stored, favorite: 1 }],
    })
    .mockResolvedValueOnce({
      ...populated,
      storedPokemon: [{ ...stored, favorite: 1, locked: 1 }],
    });
  render(<App />);
  fireEvent.click(
    await screen.findByRole("button", { name: "Meowth, Atlas slot 1" }),
  );
  fireEvent.click(screen.getByRole("button", { name: "Add to favorites" }));
  await screen.findByRole("button", {
    name: "Meowth, Atlas slot 1, favorite",
  });
  expect(request).toHaveBeenLastCalledWith("set_pokemon_flags", {
    id: "pokemon-1",
    favorite: true,
    locked: false,
  });
  fireEvent.click(screen.getByRole("button", { name: "Protect Pokémon" }));
  expect(
    await screen.findByRole("button", { name: "Unlock to move" }),
  ).toBeDisabled();
  expect(request).toHaveBeenLastCalledWith("set_pokemon_flags", {
    id: "pokemon-1",
    favorite: true,
    locked: true,
  });
});

it("builds the current and lifetime LivingDex only from deposited Pokémon", async () => {
  const stored = {
    id: "pokemon-1",
    boxId: "box-1",
    slot: 3,
    species: 133,
    speciesName: "Eevee",
    nickname: "KEEPER",
    level: 12,
    form: 0,
    shiny: true,
    gender: 1,
    isEgg: false,
    checksumValid: true,
    sourceSaveId: "save-1",
    sourceSaveName: "Hoenn",
    sourceBox: 0,
    sourceSlot: 4,
    originGame: "emerald",
    nativeFormat: "SAV3E",
    depositedAt: "2026-11-25T12:00:00Z",
    favorite: 0,
    locked: 0,
  };
  vi.mocked(request).mockResolvedValueOnce({
    ...empty,
    storedCount: 1,
    storedPokemon: [stored],
    dexRegistrations: [
      {
        species: 133,
        form: 0,
        speciesName: "Eevee",
        firstPokemonId: "pokemon-1",
        firstObservedAt: stored.depositedAt,
        eligibility: "pending",
      },
    ],
  });
  render(<App />);
  await screen.findByRole("button", { name: "Eevee, Atlas slot 4" });
  fireEvent.click(screen.getByRole("button", { name: "LivingDex" }));
  expect(
    screen.getByRole("button", { name: "Eevee, 1 currently stored" }),
  ).toBeInTheDocument();
  expect(
    document.querySelector(".dex-stats span:last-child"),
  ).toHaveTextContent("1 shiny");
  fireEvent.click(
    screen.getByRole("button", { name: "Eevee, 1 currently stored" }),
  );
  expect(
    await screen.findByRole("button", { name: "Eevee, Atlas slot 4" }),
  ).toHaveAttribute("aria-pressed", "true");
});
