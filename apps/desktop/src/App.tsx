import {
  useEffect,
  useRef,
  useState,

  type ReactNode,
  type FormEvent,
} from "react";
import {
  Archive,
  HardDrive,
  Library,
  ArrowLeftRight,
  Box as BoxIcon,
  Check,
  ChevronDown,
  ChevronRight,
  Clock3,
  CloudOff,
  Folder,
  Gamepad2,
  Grid2X2,

  Info,

  Lock,
  LockOpen,
  LoaderCircle,


  Pencil,
  Plus,
  Search,

  ShieldCheck,
  Sparkles,
  Star,
  Trash2,
  Upload,
  X,
} from "lucide-react";
import {
  configureModelPack,
  configureSpritePack,
  exportCollectionBackup,
  getModelPackStatus,
  getSpritePackStatus,
  prepareSaveImport,
  request,
  type ImportPreview,
  validBoxName,
  type Audit,
  type Box,
  type Collection,
  type Save,
  type SpritePackStatus,
  type StoredPokemon,
} from "./api";

import {
  clearSpriteCache,
  ImportReviewDialog,
  PokemonSprite,
  PokemonViewer,
  SaveBrowser,
} from "./SaveImport";
import { useGamepadNavigation } from "./gamepad";

import { WorkbenchNavigation, type Page } from "./workbench/WorkbenchNavigation";
import { IntegrationStatus } from "./workbench/IntegrationStatus";
import { WithdrawReview } from "./workbench/WithdrawReview";

const legacyGameNames: Record<string, string> = {
  E: "Pokémon Emerald",
  HG: "Pokémon HeartGold",
  US: "Pokémon Ultra Sun",
  SW: "Pokémon Sword",
  SH: "Pokémon Shield",
  ZA: "Pokémon Legends: Z-A",
  SL: "Pokémon Scarlet",
  VL: "Pokémon Violet",
  "red-blue": "Pokémon Red / Blue",
  "gold-silver": "Pokémon Gold / Silver",
  "ruby-sapphire": "Pokémon Ruby / Sapphire",
  "firered-leafgreen": "Pokémon FireRed / LeafGreen",
  "diamond-pearl": "Pokémon Diamond / Pearl",
  "heartgold-soulsilver": "Pokémon HeartGold / SoulSilver",
  "black-white": "Pokémon Black / White",
  "black2-white2": "Pokémon Black 2 / White 2",
  "x-y": "Pokémon X / Y",
  "omega-ruby-alpha-sapphire": "Pokémon Omega Ruby / Alpha Sapphire",
  "sun-moon": "Pokémon Sun / Moon",
  "ultra-sun-ultra-moon": "Pokémon Ultra Sun / Ultra Moon",
  "lets-go-pikachu-eevee": "Pokémon: Let's Go, Pikachu! / Eevee!",
  "sword-shield": "Pokémon Sword / Shield",
  "brilliant-diamond-shining-pearl":
    "Pokémon Brilliant Diamond / Shining Pearl",
  "scarlet-violet": "Pokémon Scarlet / Violet",
};

const gameIcons: Record<string, string> = {
  platinum: "/game-icons/Platinum_icon.png",
  heartgold: "/game-icons/HeartGold_Icon.png",
  "heartgold-soulsilver": "/game-icons/HeartGold_Icon.png",
  "sword-shield": "/game-icons/240px-Sword_Icon.jpg",
  "legends-arceus": "/game-icons/240px-Legends_Arceus_Icon.jpg",
};

export function App() {
  useGamepadNavigation();
  const [page, setPage] = useState<Page>("Boxes");
  const [data, setData] = useState<Collection>();
  const [selectedId, setSelectedId] = useState("box-1");
  const [selectedSlot, setSelectedSlot] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [modal, setModal] = useState<
    "create" | "rename" | "delete" | "move" | null
  >(null);
  const [name, setName] = useState("");
  const [moveBoxId, setMoveBoxId] = useState("");
  const [moveSlot, setMoveSlot] = useState(0);
  const [withdrawing, setWithdrawing] = useState<StoredPokemon>();
  const [dexMode, setDexMode] = useState<"current" | "lifetime">("current");
  const [audit, setAudit] = useState<Audit>();
  const [save, setSave] = useState<Save>();
  const [importPreview, setImportPreview] = useState<ImportPreview>();
  const [details, setDetails] = useState(false);
  const [spritePack, setSpritePack] = useState<SpritePackStatus>();
  const [modelPack, setModelPack] = useState<SpritePackStatus>();
  const searchRef = useRef<HTMLInputElement>(null);
  const box =
    data?.boxes.find((item) => item.id === selectedId) ?? data?.boxes[0];
  const boxPokemon =
    data?.storedPokemon.filter((item) => item.boxId === box?.id) ?? [];
  const selectedPokemon = boxPokemon.find((item) => item.slot === selectedSlot);
  const theme = data?.preferences.theme ?? "system";
  async function action(task: () => Promise<void>) {
    setError("");
    setBusy(true);
    try {
      await task();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  const load = () =>
    action(async () => setData(await request<Collection>("state")));
  useEffect(() => {
    void load();
  }, []);
  useEffect(() => {
    getSpritePackStatus()
      .then(setSpritePack)
      .catch(() => setSpritePack({ configured: false, name: null }));
  }, []);
  useEffect(() => {
    getModelPackStatus()
      .then(setModelPack)
      .catch(() => setModelPack({ configured: false, name: null }));
  }, []);
  useEffect(() => {
    const media = window.matchMedia("(prefers-color-scheme: dark)");
    const apply = () => {
      document.documentElement.dataset.theme =
        theme === "system" ? (media.matches ? "dark" : "light") : theme;
    };
    apply();
    media.addEventListener("change", apply);
    return () => media.removeEventListener("change", apply);
  }, [theme]);
  useEffect(() => {
    if (!notice) return;
    const timer = setTimeout(() => setNotice(""), 4000);
    return () => clearTimeout(timer);
  }, [notice]);
  useEffect(() => {
    const listener = (event: KeyboardEvent) => {
      if ((event.metaKey || event.ctrlKey) && event.key === "f") {
        event.preventDefault();
        searchRef.current?.focus();
      }
    };
    window.addEventListener("keydown", listener);
    return () => window.removeEventListener("keydown", listener);
  }, []);
  function navigate(next: Page) {
    setPage(next);
    setSearch("");
    setSave(undefined);
  }
  async function changePreference(key: string, value: string) {
    await action(async () =>
      setData(await request<Collection>("preferences", { key, value })),
    );
  }
  async function setPokemonFlags(
    pokemon: StoredPokemon,
    favorite: boolean,
    locked: boolean,
  ) {
    await action(async () => {
      setData(
        await request<Collection>("set_pokemon_flags", {
          id: pokemon.id,
          favorite,
          locked,
        }),
      );
      setNotice(
        locked !== !!pokemon.locked
          ? locked
            ? "Pokémon protected"
            : "Protection removed"
          : favorite
            ? "Added to favorites"
            : "Removed from favorites",
      );
    });
  }
  async function addSave() {
    await action(async () => {
      const preview = await prepareSaveImport();
      if (preview) setImportPreview(preview);
    });
  }
  async function chooseSpritePack() {
    await action(async () => {
      const next = await configureSpritePack();
      if (next) {
        clearSpriteCache();
        setSpritePack(next);
        setNotice("Local sprite pack connected");
      }
    });
  }
  async function chooseModelPack() {
    await action(async () => {
      const next = await configureModelPack();
      if (next) {
        setModelPack(next);
        setNotice("Local 3D model pack connected");
      }
    });
  }
  async function exportBackup() {
    await action(async () => {
      const backup = await exportCollectionBackup();
      if (backup) setNotice(`Verified backup exported · ${backup.filename}`);
    });
  }
  async function submitBox(event: FormEvent) {
    event.preventDefault();
    await action(async () => {
      if (modal === "move") {
        if (!selectedPokemon)
          throw new Error("Select a stored Pokémon before moving it.");
        const next = await request<Collection>("move_pokemon", {
          id: selectedPokemon.id,
          boxId: moveBoxId,
          slot: moveSlot,
        });
        setData(next);
        setSelectedId(moveBoxId);
        setSelectedSlot(moveSlot);
        setModal(null);
        setNotice("Pokémon moved");
        return;
      }
      const next = await request<Collection>(
        modal === "create"
          ? "create_box"
          : modal === "rename"
            ? "rename_box"
            : "delete_box",
        { id: box?.id, name },
      );
      setData(next);
      if (modal === "create")
        setSelectedId(next.boxes[next.boxes.length - 1].id);
      setModal(null);
      setNotice(modal === "delete" ? "Empty box deleted" : "Box saved");
    });
  }
  const matchingBoxes =
    data?.boxes.filter((b) =>
      b.name.toLowerCase().includes(search.toLowerCase()),
    ) ?? [];
  return (
    <div
      className="app"
      data-density={data?.preferences.density ?? "comfortable"}
    >
      <WorkbenchNavigation page={page} onNavigate={navigate} development={data?.development} />
      <div className="workspace">
        <header className="toolbar">
          <div className="breadcrumb">
            <span>{page}</span>
            {page === "Boxes" && box && (
              <>
                <ChevronRight size={14} />
                <strong>{box.name}</strong>
              </>
            )}
          </div>
          <div className="toolbar-right">
            {(page === "Boxes" || page === "Games" || page === "LivingDex") && (
              <label className="search">
                <Search size={15} />
                <input
                  ref={searchRef}
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder={
                    page === "Boxes"
                      ? "Search boxes"
                      : page === "Games"
                        ? "Search games"
                        : "Search your LivingDex"
                  }
                  aria-label={
                    page === "Boxes"
                      ? "Search boxes"
                      : page === "Games"
                        ? "Search games"
                        : "Search your LivingDex"
                  }
                />
                {search && (
                  <button
                    aria-label="Clear search"
                    onClick={() => setSearch("")}
                  >
                    <X size={13} />
                  </button>
                )}
              </label>
            )}
            <button
              className="icon-button"
              aria-label="Local storage status"
              title="Stored locally · Google Drive is not connected"
              onClick={() => {
                navigate("Settings");
                setDetails(true);
              }}
            >
              <CloudOff size={18} />
            </button>
          </div>
        </header>
        {error && (
          <div role="alert" className="error-banner">
            <Info size={18} />
            <span>{error}</span>
            <button onClick={() => setError("")} aria-label="Dismiss error">
              <X size={16} />
            </button>
          </div>
        )}
        {!data ? (
          <div className="center-state">
            <img className="welcome-icon" src="/atlas-logo.png" alt="Atlas" />
            <h1>
              {busy ? "Opening your collection" : "Your collection is local"}
            </h1>
            <p>
              {busy
                ? "Connecting to Atlas…"
                : "The desktop service is needed to open your collection."}
            </p>
            {!busy && <button onClick={load}>Try again</button>}
          </div>
        ) : (
          <>
            {page === "Integration" && <IntegrationStatus collection={data} onNavigate={navigate} />}
            {page === "Boxes" && (
              <div className="boxes-layout">
                <aside className="box-sidebar">
                  <div className="section-heading">
                    <span>COLLECTION</span>
                    <button
                      className="icon-button"
                      aria-label="Create box"
                      disabled={busy}
                      onClick={() => {
                        setName("");
                        setModal("create");
                      }}
                    >
                      <Plus size={16} />
                    </button>
                  </div>
                  <div className="folder-label">
                    <ChevronDown size={14} />
                    <Folder size={16} />
                    <span>My collection</span>
                  </div>
                  <div className="box-list">
                    {matchingBoxes.map((item) => (
                      <button
                        key={item.id}
                        className={box?.id === item.id ? "selected" : ""}
                        onClick={() => {
                          setSelectedId(item.id);
                          setSelectedSlot(null);
                        }}
                      >
                        <BoxIcon size={17} />
                        <span>{item.name}</span>
                        <small>{item.count || ""}</small>
                      </button>
                    ))}
                    {matchingBoxes.length === 0 && (
                      <p className="muted small">No matching boxes</p>
                    )}
                  </div>
                  <div className="collection-footer">
                    <Archive size={16} />
                    <span>
                      {data.storedCount} Pokémon
                      <br />
                      <small>
                        {data.boxes.length}{" "}
                        {data.boxes.length === 1 ? "box" : "boxes"} · Stored
                        locally
                      </small>
                    </span>
                  </div>
                </aside>
                <section className="box-canvas" aria-label="Box storage">
                  <div className="box-heading">
                    <h1>{box?.name}</h1>
                    <div className="inline-actions">
                      <button
                        className="icon-button"
                        title="Rename box"
                        aria-label="Rename box"
                        disabled={busy}
                        onClick={() => {
                          setName(box?.name ?? "");
                          setModal("rename");
                        }}
                      >
                        <Pencil size={15} />
                      </button>
                      <button
                        className="icon-button"
                        title={
                          data.boxes.length <= 1
                            ? "Keep at least one box"
                            : "Delete empty box"
                        }
                        aria-label="Delete empty box"
                        disabled={
                          busy || data.boxes.length <= 1 || !!box?.count
                        }
                        onClick={() => setModal("delete")}
                      >
                        <Trash2 size={15} />
                      </button>
                    </div>
                  </div>
                  <div
                    className={`grid-wrap size-${data.preferences.spriteSize}`}
                  >
                    <div className="slot-grid" aria-label="30 storage slots">
                      {Array.from({ length: 30 }, (_, i) => {
                        const pokemon = boxPokemon.find(
                          (item) => item.slot === i,
                        );
                        return (
                          <button
                            key={i}
                            className={`slot atlas-slot ${pokemon ? "occupied" : ""} ${selectedSlot === i ? "active" : ""}`}
                            aria-label={
                              pokemon
                                ? `${pokemon.speciesName}, Atlas slot ${i + 1}${pokemon.favorite ? ", favorite" : ""}${pokemon.locked ? ", protected" : ""}`
                                : `Empty slot ${i + 1}`
                            }
                            aria-pressed={selectedSlot === i}
                            onClick={() => setSelectedSlot(i)}
                            onKeyDown={(e) => {
                              const delta = (
                                {
                                  ArrowRight: 1,
                                  ArrowLeft: -1,
                                  ArrowDown: 6,
                                  ArrowUp: -6,
                                } as Record<string, number>
                              )[e.key];
                              if (delta !== undefined) {
                                e.preventDefault();
                                const next = Math.max(
                                  0,
                                  Math.min(29, i + delta),
                                );
                                (
                                  e.currentTarget.parentElement?.children[
                                    next
                                  ] as HTMLElement
                                ).focus();
                                setSelectedSlot(next);
                              }
                            }}
                          >
                            {pokemon ? (
                              <>
                                <small className="sprite-number">
                                  #{String(pokemon.species).padStart(3, "0")}
                                </small>
                                <PokemonSprite pokemon={pokemon} />
                                {!!pokemon.shiny && (
                                  <small
                                    className="shiny-mark"
                                    aria-label="Shiny"
                                  >
                                    ✦
                                  </small>
                                )}
                                <span className="slot-flags" aria-hidden="true">
                                  {!!pokemon.favorite && (
                                    <Star size={11} fill="currentColor" />
                                  )}
                                  {!!pokemon.locked && <Lock size={11} />}
                                </span>
                              </>
                            ) : (
                              <span />
                            )}
                          </button>
                        );
                      })}
                    </div>
                  </div>
                  {!boxPokemon.length && (
                    <div className="empty-box-caption">
                      <h2>A home for every journey.</h2>
                      <p>
                        Open a managed save in Games and choose “Store in Atlas”
                        to make your first deposit.
                      </p>
                      <button
                        className="text-button"
                        onClick={() => navigate("Games")}
                      >
                        Go to Games <ChevronRight size={14} />
                      </button>
                    </div>
                  )}
                  <footer className="box-footer">
                    <span>
                      <Grid2X2 size={15} /> 6 × 5
                    </span>
                    <span>{box?.count ?? 0} / 30 slots</span>
                    <span>
                      {selectedSlot === null
                        ? "No selection"
                        : `Slot ${selectedSlot + 1} · ${selectedPokemon?.speciesName ?? "Empty"}`}
                    </span>
                  </footer>
                </section>
                <aside
                  className={`inspector ${selectedPokemon ? "has-selection" : ""}`}
                >
                  <div className="section-heading">
                    <span>INSPECTOR</span>
                    {selectedPokemon && (
                      <button
                        className="icon-button inspector-close"
                        data-gamepad-back
                        aria-label="Close Pokémon details"
                        onClick={() => setSelectedSlot(null)}
                      >
                        <X size={16} />
                      </button>
                    )}
                  </div>
                  {selectedPokemon ? (
                    <StoredPokemonInspector
                      pokemon={selectedPokemon}
                      performanceMode={data.preferences.performanceMode}
                      onFavorite={() =>
                        void setPokemonFlags(
                          selectedPokemon,
                          !selectedPokemon.favorite,
                          !!selectedPokemon.locked,
                        )
                      }
                      onLock={() =>
                        void setPokemonFlags(
                          selectedPokemon,
                          !!selectedPokemon.favorite,
                          !selectedPokemon.locked,
                        )
                      }
                      onMove={() => {
                        setMoveBoxId(selectedPokemon.boxId);
                        setMoveSlot(selectedPokemon.slot);
                        setModal("move");
                      }}
                      onWithdraw={() => setWithdrawing(selectedPokemon)}
                      onOpenAssets={() => navigate("Settings")}
                    />
                  ) : (
                    <div className="inspector-empty">
                      <div className="outline-icon">
                        <BoxIcon size={27} />
                      </div>
                      <h2>
                        {selectedSlot !== null
                          ? "An open space"
                          : "Every detail, preserved"}
                      </h2>
                      <p>
                        {selectedSlot !== null
                          ? `Slot ${selectedSlot + 1} is ready for a deposit.`
                          : "Select a stored Pokémon to explore its origin and move it between boxes."}
                      </p>
                    </div>
                  )}
                  <div className="inspector-note">
                    <ShieldCheck size={17} />
                    <p>
                      Atlas storage is local and transactional. Export and
                      writes to external game saves remain disabled.
                    </p>
                  </div>
                </aside>
              </div>
            )}
            {page === "Games" && save && (
              <SaveBrowser
                save={save}
                performanceMode={data.preferences.performanceMode}
                onBack={() => setSave(undefined)}
                onOpenAssets={() => navigate("Settings")}
                onCollectionChanged={(next) => {
                  setData(next);
                  setNotice("Pokémon stored in Atlas");
                }}
              />
            )}
            {page === "Games" && !save && (
              <section className="page-content">
                <div className="page-heading">
                  <div>
                    <h1>Your games</h1>
                    <p>Import and inspect managed save copies.</p>
                  </div>
                  <button className="primary" onClick={addSave} disabled={busy}>
                    {busy ? (
                      <LoaderCircle size={16} className="spin" />
                    ) : (
                      <Upload size={16} />
                    )}{" "}
                    Import Save
                  </button>
                </div>
                <div className="notice-line">
                  <ShieldCheck size={17} />
                  <span>
                    Atlas works from a managed copy and immutable backup. Your
                    original file is never changed.
                  </span>
                </div>
                {data.saves.length === 0 ? (
                  <Empty
                    icon={<Gamepad2 size={34} />}
                    title="A collection of adventures"
                    text="Import a supported native save, review its contents, and give your playthrough a name. You can then deposit boxed Pokémon into Atlas storage."
                  />
                ) : (
                  <div className="save-list">
                    {data.saves
                      .filter((s) =>
                        `${s.name} ${s.game} ${s.trainer}`
                          .toLowerCase()
                          .includes(search.toLowerCase()),
                      )
                      .map((s) => {
                        const gameName =
                          data.compatibility.find((g) => g.id === s.game)
                            ?.name ??
                          legacyGameNames[s.game] ??
                          s.game;
                        return (
                          <button
                            key={s.id}
                            className="save-row"
                            onClick={() => setSave(s)}
                          >
                            {gameIcons[s.game] && <img className="game-cover" src={gameIcons[s.game]} alt="" />}
                            <span>
                              <strong>{s.name}</strong>
                              <small>
                                {gameName} ·{" "}
                                {s.trainer || "Trainer unavailable"}
                              </small>
                            </span>
                            <span className="save-count">{s.boxed} boxed</span>
                            <span className="status-label">Managed</span>
                            <ChevronRight size={17} />
                          </button>
                        );
                      })}
                  </div>
                )}
                <div className="secondary-note">
                  <h2>What is supported?</h2>
                  <p>
                    Recognized official formats can be imported as exact managed
                    copies after checksum and bounded box-layout validation.
                    Boxed Pokémon can be deposited into local Atlas storage;
                    each deposit removes exactly one record from the managed
                    working copy and retains the immutable initial backup.
                  </p>
                  <p>
                    Atlas still does not write to your original file or external
                    emulator/console saves. Withdrawals, exports, cross-game
                    transfers, ROM hacks, and Switch 2 Edition equivalence
                    remain disabled or unverified.
                  </p>
                  <details className="compatibility-details">
                    <summary>
                      View the complete compatibility registry (
                      {data.compatibility.length} targets)
                    </summary>
                    <div className="compatibility-list">
                      {data.compatibility.map((game) => (
                        <div key={game.id} className="compatibility-row">
                          <span>
                            <strong>{game.name}</strong>
                            <small>
                              {game.platform} · {game.format}
                            </small>
                          </span>
                          <span>{game.read.replaceAll("-", " ")}</span>
                        </div>
                      ))}
                    </div>
                  </details>
                </div>
              </section>
            )}
            {page === "LivingDex" && (
              <LivingDexPage
                data={data}
                search={search}
                mode={dexMode}
                onMode={setDexMode}
                onOpenPokemon={(pokemon) => {
                  setSelectedId(pokemon.boxId);
                  setSelectedSlot(pokemon.slot);
                  navigate("Boxes");
                }}
              />
            )}
            {page === "Transfers" && (
              <section className="page-content transfers">
                <div className="page-heading">
                  <div>
                    <h1>Transfers</h1>
                    <p>Review transfer availability and validation requirements.</p>
                  </div>
                </div>
                <div className="notice-line">
                  <ShieldCheck size={17} />
                  <span>
                    Transfers are disabled until native writes and recovery are
                    verified.
                  </span>
                </div>
                <div className="transfer-layout">
                  <TransferBox title="Source" subtitle="No eligible source" />
                  <ArrowLeftRight className="transfer-arrow" size={23} />
                  <TransferBox
                    title="Destination"
                    subtitle="No verified destination"
                  />
                </div>
                <footer className="transfer-footer">
                  <span>No transfers staged</span>
                  <button className="primary" disabled>
                    Apply Transfers
                  </button>
                </footer>
                <p className="muted small">
                  Importing a save never deposits or duplicates its Pokémon.
                  Cross-generation routes will be enabled individually after
                  validation.
                </p>
              </section>
            )}
            {page === "Settings" && (
              <section className="page-content settings">
                <div className="page-heading">
                  <div>
                    <h1>Settings</h1>
                    <p>Local configuration, assets and integrity checks.</p>
                  </div>
                </div>
                <h2>Appearance</h2>
                <Setting
                  label="Theme"
                  description="A familiar light or dark workspace."
                >
                  <select
                    aria-label="Theme"
                    disabled={busy}
                    value={theme}
                    onChange={(e) => changePreference("theme", e.target.value)}
                  >
                    <option value="system">System</option>
                    <option value="light">Light</option>
                    <option value="dark">Dark</option>
                  </select>
                </Setting>
                <Setting
                  label="Density"
                  description="Spacing in navigation and lists."
                >
                  <select
                    aria-label="Density"
                    disabled={busy}
                    value={data.preferences.density}
                    onChange={(e) =>
                      changePreference("density", e.target.value)
                    }
                  >
                    <option value="comfortable">Comfortable</option>
                    <option value="compact">Compact</option>
                  </select>
                </Setting>
                <Setting
                  label="Slot size"
                  description="Adjust the size of your box grid."
                >
                  <select
                    aria-label="Slot size"
                    disabled={busy}
                    value={data.preferences.spriteSize}
                    onChange={(e) =>
                      changePreference("spriteSize", e.target.value)
                    }
                  >
                    <option value="small">Small</option>
                    <option value="medium">Medium</option>
                    <option value="large">Large</option>
                  </select>
                </Setting>
                <h2>Performance</h2>
                <Setting
                  label="3D viewer"
                  description="Battery saver pauses model animation and removes dynamic shadows. Hidden viewers always pause automatically."
                >
                  <select
                    aria-label="3D viewer performance"
                    disabled={busy}
                    value={data.preferences.performanceMode}
                    onChange={(e) =>
                      changePreference("performanceMode", e.target.value)
                    }
                  >
                    <option value="balanced">Balanced</option>
                    <option value="battery">Battery saver</option>
                  </select>
                </Setting>
                <h2>Storage & integrity</h2>
                <Setting
                  label="Local collection"
                  description="Your collection is stored on this device. No account or telemetry."
                >
                  <span className="status-label">
                    <HardDrive size={14} /> Local
                  </span>
                </Setting>
                <Setting
                  label="Collection backup"
                  description="Export a complete, verified recovery copy containing Atlas boxes, Pokémon records, provenance, and managed saves."
                >
                  <button disabled={busy} onClick={exportBackup}>
                    Export backup…
                  </button>
                </Setting>
                <Setting
                  label="Collection integrity"
                  description="Check database references, ownership records, and snapshot hashes."
                >
                  <button
                    disabled={busy}
                    onClick={() =>
                      action(async () =>
                        setAudit(await request<Audit>("audit")),
                      )
                    }
                  >
                    Run audit
                  </button>
                </Setting>
                {audit && (
                  <div
                    className={audit.healthy ? "audit-result" : "error-banner"}
                    role="status"
                  >
                    <ShieldCheck size={18} />
                    <div>
                      <strong>
                        {audit.healthy
                          ? "No integrity issues found"
                          : "Review required"}
                      </strong>
                      <p>
                        {audit.checkedSnapshots} native snapshots checked ·{" "}
                        {new Date(audit.checkedAt).toLocaleTimeString()}
                      </p>
                      {audit.findings.map((f) => (
                        <p key={f}>{f}</p>
                      ))}
                    </div>
                  </div>
                )}
                <h2>Google Drive</h2>
                <Setting
                  label="Not connected"
                  description="Cloud synchronization is not available in this build."
                >
                  <CloudOff size={20} />
                </Setting>
                <details
                  open={details}
                  onToggle={(e) => setDetails(e.currentTarget.open)}
                >
                  <summary>About cloud availability</summary>
                  <p>
                    Local collections work offline. Google authorization and
                    exclusive-writer coordination must be verified before
                    synchronization can be enabled.
                  </p>
                </details>
                <h2>Assets & compatibility</h2>
                <Setting
                  label="Pokémon sprites"
                  description="Connect a local PokeAPI-style pack. Atlas reads exact base, shiny, and female PNG variants offline and never uploads them."
                >
                  <div className="asset-setting">
                    <span className="muted small">
                      {spritePack?.configured
                        ? (spritePack.name ?? "Connected locally")
                        : "Not installed"}
                    </span>
                    <button disabled={busy} onClick={chooseSpritePack}>
                      {spritePack?.configured
                        ? "Change folder"
                        : "Choose folder"}
                    </button>
                  </div>
                </Setting>
                <Setting
                  label="Animated 3D models"
                  description="Layer local GLB packs. Atlas chooses an exact model with embedded animation before an exact static fallback and keeps every pack off cloud sync."
                >
                  <div className="asset-setting">
                    <span className="muted small">
                      {modelPack?.configured
                        ? (modelPack.name ?? "Connected locally")
                        : "Not installed"}
                    </span>
                    <button disabled={busy} onClick={chooseModelPack}>
                      {modelPack?.configured
                        ? "Add model pack"
                        : "Choose folder"}
                    </button>
                  </div>
                </Setting>
                <details>
                  <summary>Supported visual asset layouts</summary>
                  <p>
                    Sprites: choose a root containing{" "}
                    <code>sprites/pokemon/1.png</code>, or that{" "}
                    <code>pokemon</code> folder. Models: choose a root
                    containing <code>models/opt/regular/1.glb</code>,{" "}
                    <code>regular/1.glb</code>, or a folder containing{" "}
                    <code>1.glb</code>. Multiple model packs are layered; exact
                    animated files win over exact static files. Matching{" "}
                    <code>shiny</code> and <code>-F</code>/<code>-M</code>{" "}
                    variants are preferred. Unmapped forms use the exact 2D
                    fallback instead of another 3D form.
                  </p>
                </details>
                <Setting
                  label="Native save writes"
                  description="All deposits, withdrawals, and cross-game transfers remain disabled."
                >
                  <span className="muted small">Unverified</span>
                </Setting>
                <div className="about">
                  <img src="/atlas-logo.png" alt="" />
                  <div>
                    <strong>
                      Atlas <span>0.1.0 · Development</span>
                    </strong>
                    <p>Every Pokémon. Every generation. One home.</p>
                    <small>
                      Uses PKHeX.Core (GPL-3.0-or-later). Local development
                      build; not a production release.
                    </small>
                  </div>
                </div>
              </section>
            )}
          </>
        )}
        {notice && (
          <div role="status" className="toast">
            <Check size={16} />
            {notice}
          </div>
        )}
        <div className="controller-hints" aria-hidden="true">
          <span>
            <kbd>A</kbd> Select
          </span>
          <span>
            <kbd>B</kbd> Back
          </span>
          <span>
            <kbd>+</kbd> Navigate
          </span>
        </div>
      </div>
      {modal && (
        <Dialog
          title={
            modal === "create"
              ? "New box"
              : modal === "rename"
                ? "Rename box"
                : modal === "move"
                  ? "Move Pokémon"
                  : "Delete empty box?"
          }
          onClose={() => !busy && setModal(null)}
        >
          <form onSubmit={submitBox}>
            {error && (
              <p role="alert" className="dialog-error">
                {error}
              </p>
            )}
            {modal === "delete" ? (
              <p>
                “{box?.name}” will be removed from your collection. It contains
                no Pokémon.
              </p>
            ) : modal === "move" ? (
              <div className="move-fields">
                <label className="form-label">
                  Destination box
                  <select
                    value={moveBoxId}
                    onChange={(e) => {
                      setMoveBoxId(e.target.value);
                      const occupied = new Set(
                        (data?.storedPokemon ?? [])
                          .filter(
                            (p) =>
                              p.boxId === e.target.value &&
                              p.id !== selectedPokemon?.id,
                          )
                          .map((p) => p.slot),
                      );
                      setMoveSlot(
                        Array.from({ length: 30 }, (_, i) => i).find(
                          (i) => !occupied.has(i),
                        ) ?? 0,
                      );
                    }}
                  >
                    {(data?.boxes ?? []).map((item) => (
                      <option key={item.id} value={item.id}>
                        {item.name}
                      </option>
                    ))}
                  </select>
                </label>
                <label className="form-label">
                  Slot
                  <select
                    value={moveSlot}
                    onChange={(e) => setMoveSlot(Number(e.target.value))}
                  >
                    {Array.from({ length: 30 }, (_, i) => {
                      const occupied = (data?.storedPokemon ?? []).some(
                        (p) =>
                          p.boxId === moveBoxId &&
                          p.slot === i &&
                          p.id !== selectedPokemon?.id,
                      );
                      return (
                        <option key={i} value={i} disabled={occupied}>
                          {i + 1}
                          {occupied ? " · Occupied" : ""}
                        </option>
                      );
                    })}
                  </select>
                </label>
              </div>
            ) : (
              <label className="form-label">
                Box name
                <input
                  autoFocus
                  maxLength={60}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  placeholder="e.g. Johto favorites"
                />
              </label>
            )}
            <div className="dialog-actions">
              <button
                type="button"
                data-gamepad-back
                disabled={busy}
                onClick={() => setModal(null)}
              >
                Cancel
              </button>
              <button
                className={modal === "delete" ? "danger" : "primary"}
                disabled={
                  busy ||
                  ((modal === "create" || modal === "rename") &&
                    !validBoxName(name))
                }
              >
                {modal === "delete"
                  ? "Delete box"
                  : modal === "move"
                    ? "Move"
                    : "Save box"}
              </button>
            </div>
          </form>
        </Dialog>
      )}
      {withdrawing && data && (
        <WithdrawReview
          pokemon={withdrawing}
          saves={data.saves}
          onClose={() => {
            setWithdrawing(undefined);
            // An unconfirmed apply may still have committed; reload to show it.
            void action(async () => setData(await request<Collection>("state")));
          }}
          onDone={(next) => {
            setData(next);
            setWithdrawing(undefined);
            setSelectedSlot(null);
            setNotice("Returned to the managed save. Original file untouched.");
          }}
        />
      )}
      {importPreview && (
        <ImportReviewDialog
          preview={importPreview}
          onCancel={() => setImportPreview(undefined)}
          onImported={(next) => {
            setData(next);
            setImportPreview(undefined);
            setPage("Games");
            setSearch("");
            setNotice("Save imported. Original file untouched.");
          }}
        />
      )}
    </div>
  );
}
function StoredPokemonInspector({
  pokemon,
  onMove,
  onFavorite,
  onLock,
  onWithdraw,
  onOpenAssets,
  performanceMode,
}: {
  pokemon: StoredPokemon;
  onWithdraw: () => void;
  onMove: () => void;
  onFavorite: () => void;
  onLock: () => void;
  onOpenAssets: () => void;
  performanceMode: "balanced" | "battery";
}) {
  return (
    <div className="atlas-pokemon-inspector">
      <div className="pokemon-title">
        <div>
          <span className="eyebrow">Stored Pokémon</span>
          <h2>{pokemon.isEgg ? "Egg" : pokemon.speciesName}</h2>
        </div>
        <div className="pokemon-meta">
          <span>Lv. {pokemon.level}</span>
          {pokemon.form > 0 && <span>Form {pokemon.form}</span>}
          {!!pokemon.shiny && <span className="shiny-pill">Shiny ✦</span>}
        </div>
      </div>
      {!pokemon.isEgg && (
        <PokemonViewer
          pokemon={pokemon}
          onOpenAssets={onOpenAssets}
          performanceMode={performanceMode}
        />
      )}
      <dl className="save-details">
        <dt>Nickname</dt>
        <dd>{pokemon.nickname.trim() || "—"}</dd>
        <dt>Origin</dt>
        <dd>{pokemon.sourceSaveName || pokemon.originGame}</dd>
        <dt>Deposited</dt>
        <dd>{new Date(pokemon.depositedAt).toLocaleDateString()}</dd>
        <dt>Native record</dt>
        <dd>{pokemon.nativeFormat}</dd>
      </dl>
      <div className="pokemon-actions">
        <button
          aria-pressed={!!pokemon.favorite}
          aria-label={
            pokemon.favorite ? "Remove from favorites" : "Add to favorites"
          }
          onClick={onFavorite}
        >
          <Star size={15} fill={pokemon.favorite ? "currentColor" : "none"} />
          {pokemon.favorite ? "Favorited" : "Favorite"}
        </button>
        <button
          aria-pressed={!!pokemon.locked}
          aria-label={pokemon.locked ? "Remove protection" : "Protect Pokémon"}
          onClick={onLock}
        >
          {pokemon.locked ? <Lock size={15} /> : <LockOpen size={15} />}
          {pokemon.locked ? "Protected" : "Protect"}
        </button>
      </div>
      <button onClick={onMove} disabled={!!pokemon.locked}>
        <ArrowLeftRight size={15} />
        {pokemon.locked ? "Unlock to move" : "Move to another slot"}
      </button>
      <button onClick={onWithdraw} disabled={!!pokemon.locked}>
        <ArrowLeftRight size={15} />
        {pokemon.locked ? "Unlock to return" : "Return to a save"}
      </button>
    </div>
  );
}
function LivingDexPage({
  data,
  search,
  mode,
  onMode,
  onOpenPokemon,
}: {
  data: Collection;
  search: string;
  mode: "current" | "lifetime";
  onMode: (mode: "current" | "lifetime") => void;
  onOpenPokemon: (pokemon: StoredPokemon) => void;
}) {
  type DexEntry = {
    species: number;
    form: number;
    speciesName: string;
    firstObservedAt: string;
    eligibility: string;
    current: StoredPokemon[];
  };
  const current = new Map<string, StoredPokemon[]>();
  for (const pokemon of data.storedPokemon) {
    if (pokemon.isEgg || !pokemon.checksumValid) continue;
    const key = `${pokemon.species}:${pokemon.form}`;
    current.set(key, [...(current.get(key) ?? []), pokemon]);
  }
  const entries = new Map<string, DexEntry>();
  for (const registration of data.dexRegistrations) {
    const key = `${registration.species}:${registration.form}`;
    entries.set(key, { ...registration, current: current.get(key) ?? [] });
  }
  for (const [key, pokemon] of current)
    if (!entries.has(key))
      entries.set(key, {
        species: pokemon[0].species,
        form: pokemon[0].form,
        speciesName: pokemon[0].speciesName,
        firstObservedAt: pokemon[0].depositedAt,
        eligibility: "pending",
        current: pokemon,
      });
  const query = search.trim().toLowerCase();
  const visible = [...entries.values()]
    .filter((entry) => mode === "lifetime" || entry.current.length > 0)
    .filter(
      (entry) =>
        !query ||
        `${entry.species} ${entry.speciesName} ${entry.current.map((p) => p.nickname).join(" ")}`
          .toLowerCase()
          .includes(query),
    )
    .sort((a, b) => a.species - b.species || a.form - b.form);
  const currentSpecies = [...current.values()].length;
  const shinySpecies = [...current.values()].filter((pokemon) =>
    pokemon.some((p) => p.shiny),
  ).length;
  return (
    <section className="page-content livingdex-page">
      <div className="page-heading livingdex-heading">
        <div>
          <h1>LivingDex</h1>
          <p>
            Your current collection and every species you have safely deposited.
          </p>
        </div>
        <div className="dex-stats">
          <span>
            <strong>{currentSpecies}</strong> current
          </span>
          <span>
            <strong>{data.dexRegistrations.length}</strong> lifetime
          </span>
          <span>
            <Sparkles size={14} />
            <strong>{shinySpecies}</strong> shiny
          </span>
        </div>
      </div>
      <div className="dex-toolbar">
        <div className="segmented" aria-label="LivingDex view">
          <button
            aria-pressed={mode === "current"}
            onClick={() => onMode("current")}
          >
            <Library size={15} /> Current
          </button>
          <button
            aria-pressed={mode === "lifetime"}
            onClick={() => onMode("lifetime")}
          >
            <Clock3 size={15} /> Lifetime
          </button>
        </div>
        <p>
          {mode === "current"
            ? "Only Pokémon presently stored in Atlas."
            : "First-observed registrations remain after a future withdrawal."}
        </p>
      </div>
      {visible.length ? (
        <div className="dex-grid">
          {visible.map((entry) => {
            const representative = entry.current[0];
            const visual = representative ?? {
              slot: 0,
              species: entry.species,
              speciesName: entry.speciesName,
              nickname: "",
              level: 0,
              form: entry.form,
              shiny: false,
              gender: 2,
              isEgg: false,
              checksumValid: true,
            };
            return (
              <button
                className={`dex-card ${representative ? "" : "historical"}`}
                key={`${entry.species}:${entry.form}`}
                disabled={!representative}
                onClick={() => representative && onOpenPokemon(representative)}
                aria-label={`${entry.speciesName}${entry.form ? ` form ${entry.form}` : ""}, ${representative ? `${entry.current.length} currently stored` : "lifetime registration"}`}
              >
                <span className="dex-number">
                  #{String(entry.species).padStart(4, "0")}
                </span>
                <span className="dex-art">
                  <PokemonSprite pokemon={visual} />
                </span>
                <span className="dex-card-title">{entry.speciesName}</span>
                <span className="dex-card-meta">
                  {entry.form ? `Form ${entry.form} · ` : ""}
                  {representative
                    ? `${entry.current.length} stored${entry.current.some((p) => p.shiny) ? " · Shiny ✦" : ""}`
                    : `First seen ${new Date(entry.firstObservedAt).toLocaleDateString()}`}
                </span>
              </button>
            );
          })}
        </div>
      ) : (
        <Empty
          icon={<Library size={34} />}
          title={query ? "No matching registrations" : "Your story starts here"}
          text={
            query
              ? "Try a species name, nickname, or National Dex number."
              : "Only Pokémon explicitly stored in Atlas count toward the current LivingDex. Save imports alone do not contribute."
          }
        />
      )}
      <div className="dex-footnote">
        <ShieldCheck size={16} />
        <p>
          Registration records observed deposits; they do not claim legality or
          gameplay authenticity. Completion totals remain intentionally
          unestimated until the species/form metadata registry is verified.
        </p>
      </div>
    </section>
  );
}
function Empty({
  icon,
  title,
  text,
}: {
  icon: ReactNode;
  title: string;
  text: string;
}) {
  return (
    <div className="empty-page">
      <span className="empty-icon">{icon}</span>
      <h2>{title}</h2>
      <p>{text}</p>
    </div>
  );
}
function Setting({
  label,
  description,
  children,
}: {
  label: string;
  description: string;
  children: ReactNode;
}) {
  return (
    <div className="setting">
      <div>
        <strong>{label}</strong>
        <p>{description}</p>
      </div>
      {children}
    </div>
  );
}
function TransferBox({ title, subtitle }: { title: string; subtitle: string }) {
  return (
    <section className="transfer-box">
      <h2>{title}</h2>
      <p>{subtitle}</p>
      <div className="slot-grid" aria-hidden="true">
        {Array.from({ length: 30 }, (_, i) => (
          <div className="slot" key={i} />
        ))}
      </div>
    </section>
  );
}
function Dialog({
  title,
  children,
  onClose,
}: {
  title: string;
  children: ReactNode;
  onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current;
    dialog?.showModal();
    return () => dialog?.close();
  }, []);
  return (
    <dialog
      ref={ref}
      aria-label={title}
      onCancel={(e) => {
        e.preventDefault();
        onClose();
      }}
    >
      <div className="dialog-title">
        <h2>{title}</h2>
        <button data-gamepad-back aria-label="Close dialog" onClick={onClose}>
          <X size={18} />
        </button>
      </div>
      {children}
    </dialog>
  );
}
