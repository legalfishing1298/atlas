import {
  createElement,
  useEffect,
  useRef,
  useState,
  type FormEvent,
} from "react";
import {
  ArrowLeft,
  Check,
  ChevronLeft,
  ChevronRight,
  FileCheck2,
  Info,
  LoaderCircle,
  ShieldCheck,
  X,
} from "lucide-react";
import {
  cancelSaveImport,
  confirmSaveImport,
  getModelPackStatus,
  getPokemonModel,
  getPokemonSprite,
  getSpritePackStatus,
  request,
  validBoxName,
  type BoxedPokemon,
  type Collection,
  type DepositPreview,
  type ImportPreview,
  type Save,
  type SaveDetail,
  type VisualAsset,
} from "./api";
import { DepositReview } from "./workbench/DepositReview";

const spriteCache = new Map<string, VisualAsset>();
const modelViewerHost = self as typeof self & {
  ModelViewerElement?: { dracoDecoderLocation?: string };
};
modelViewerHost.ModelViewerElement ??= {};
// The connected GLBs use Draco compression. Keep decoding fully offline instead
// of allowing model-viewer to request its default decoder from a Google CDN.
modelViewerHost.ModelViewerElement.dracoDecoderLocation = "/draco/";
export type AnimatedModelViewer = HTMLElement & {
  availableAnimations?: readonly string[];
  animationName?: string;
  play?: (options?: { repetitions?: number }) => void;
  pause?: () => void;
};
export function chooseIdleAnimation(
  animations: readonly string[],
): string | undefined {
  const priorities = [
    /defaultwait.*loop/i,
    /battlewait.*loop/i,
    /idle.*loop/i,
    /idle/i,
    /wait.*loop/i,
    /wait/i,
  ];
  for (const pattern of priorities) {
    const match = animations.find((name) => pattern.test(name));
    if (match) return match;
  }
  const action =
    /attack|roar|damage|\bko\b|jump|\brun\b|\bwalk\b|turn_|sleep|eat|stun|down|land|notice|hate|glad|refresh|appear|fight/i;
  return animations.find((name) => !action.test(name));
}
export function playIdleAnimation(
  element: AnimatedModelViewer,
): string | undefined {
  const idle = chooseIdleAnimation(element.availableAnimations ?? []);
  if (!idle) return;
  element.animationName = idle;
  element.play?.({ repetitions: Infinity });
  return idle;
}
export function ensureModelIdle(
  element: AnimatedModelViewer,
): string | undefined {
  const idle = playIdleAnimation(element);
  element.classList.toggle("procedural-idle", !idle);
  return idle;
}
export function setModelPlayback(
  element: AnimatedModelViewer,
  active: boolean,
  animationsEnabled: boolean,
): string | undefined {
  if (!active || !animationsEnabled) {
    element.pause?.();
    element.classList.remove("procedural-idle");
    return;
  }
  return ensureModelIdle(element);
}
export function clearSpriteCache() {
  spriteCache.clear();
}
export function PokemonSprite({
  pokemon,
  large = false,
}: {
  pokemon: BoxedPokemon;
  large?: boolean;
}) {
  const key = `${pokemon.species}:${pokemon.form}:${pokemon.shiny ? 1 : 0}:${pokemon.gender}`;
  const [source, setSource] = useState<VisualAsset | null | undefined>(() =>
    spriteCache.get(key),
  );
  useEffect(() => {
    let active = true;
    if (!pokemon.checksumValid || pokemon.isEgg) {
      setSource(null);
      return;
    }
    const cached = spriteCache.get(key);
    if (cached) {
      setSource(cached);
      return;
    }
    getPokemonSprite(pokemon)
      .then((value) => {
        if (value) spriteCache.set(key, value);
        if (active) setSource(value);
      })
      .catch(() => {
        if (active) setSource(null);
      });
    return () => {
      active = false;
    };
  }, [key, pokemon]);
  return source ? (
    <>
      <img
        className={`pokemon-sprite ${large ? "pokemon-sprite-large" : ""}`}
        src={source.source}
        alt=""
      />
      {!source.exact && (
        <span
          className="variant-fallback-mark"
          title="Base-species artwork shown for this form"
        >
          Form {pokemon.form}
        </span>
      )}
    </>
  ) : (
    <strong>{pokemon.isEgg ? "Egg" : pokemon.speciesName}</strong>
  );
}

export function PokemonViewer({
  pokemon,
  onOpenAssets,
  performanceMode = "balanced",
}: {
  pokemon: BoxedPokemon;
  onOpenAssets: () => void;
  performanceMode?: "balanced" | "battery";
}) {
  const container = useRef<HTMLDivElement | null>(null);
  const viewer = useRef<HTMLElement | null>(null);
  const visible = useRef(true);
  const [model, setModel] = useState<VisualAsset | null>();
  const [modelConfigured, setModelConfigured] = useState(false);
  const [spriteConfigured, setSpriteConfigured] = useState(false);
  const [modelFailed, setModelFailed] = useState(false);
  const [viewerReady, setViewerReady] = useState(false);
  useEffect(() => {
    let active = true;
    setModel(undefined);
    setModelFailed(false);
    import("@google/model-viewer")
      .then(() => {
        if (active) setViewerReady(true);
      })
      .catch(() => {
        if (active) setModelFailed(true);
      });
    Promise.all([getModelPackStatus(), getSpritePackStatus()])
      .then(([models, sprites]) => {
        if (active) {
          setModelConfigured(models.configured);
          setSpriteConfigured(sprites.configured);
        }
      })
      .catch(() => {});
    if (!pokemon.checksumValid || pokemon.isEgg) {
      setModel(null);
      return () => {
        active = false;
      };
    }
    getPokemonModel(pokemon)
      .then((value) => {
        if (active) setModel(value);
      })
      .catch(() => {
        if (active) {
          setModel(null);
          setModelFailed(true);
        }
      });
    return () => {
      active = false;
    };
  }, [pokemon]);
  function syncPlayback() {
    const element = viewer.current as AnimatedModelViewer | null;
    if (!element) return;
    setModelPlayback(
      element,
      visible.current && !document.hidden,
      performanceMode === "balanced",
    );
  }
  useEffect(() => {
    const host = container.current;
    const visibilityChanged = () => syncPlayback();
    document.addEventListener("visibilitychange", visibilityChanged);
    let observer: IntersectionObserver | undefined;
    if (host && "IntersectionObserver" in window) {
      observer = new IntersectionObserver(([entry]) => {
        visible.current = entry?.isIntersecting ?? true;
        syncPlayback();
      });
      observer.observe(host);
    }
    syncPlayback();
    return () => {
      document.removeEventListener("visibilitychange", visibilityChanged);
      observer?.disconnect();
      (viewer.current as AnimatedModelViewer | null)?.pause?.();
    };
  }, [model, viewerReady, performanceMode]);
  function revealCompositedModel() {
    const element = viewer.current;
    if (!element) return;
    // WKWebView on current macOS releases can leave a live WebGL layer visually
    // stale. A layer-local nudge followed by resize forces it to present the
    // frame without recreating the model or changing the user's camera.
    element.style.transform = "translateZ(0.01px)";
    requestAnimationFrame(() => {
      element.style.transform = "translateZ(0)";
      window.dispatchEvent(new Event("resize"));
    });
  }
  function handleModelLoad() {
    syncPlayback();
    revealCompositedModel();
  }
  const modelElement =
    model && viewerReady && !modelFailed
      ? createElement("model-viewer", {
          ref: (element: HTMLElement | null) => {
            viewer.current = element;
          },
          src: model.source,
          alt: `Interactive 3D model of ${pokemon.speciesName}`,
          "camera-controls": true,
          autoplay: false,
          loading: performanceMode === "battery" ? "lazy" : "eager",
          reveal: "auto",
          "interaction-prompt": "none",
          "shadow-intensity": performanceMode === "battery" ? "0" : "0.35",
          exposure: "1",
          onLoad: handleModelLoad,
          onError: () => setModelFailed(true),
        })
      : null;
  return (
    <div
      ref={container}
      className="pokemon-viewer"
      aria-busy={model === undefined}
      data-performance={performanceMode}
    >
      {modelElement ?? (
        <div className="viewer-fallback">
          <PokemonSprite pokemon={pokemon} large />
          {model === undefined ? (
            <span>Loading viewer…</span>
          ) : (
            <span>
              {modelConfigured
                ? "Exact 3D model unavailable; showing 2D fallback."
                : "3D model pack is not connected."}
            </span>
          )}
        </div>
      )}
      {!modelConfigured && !spriteConfigured && (
        <div className="asset-empty-state">
          <span>No visual asset packs are connected.</span>
          <button onClick={onOpenAssets}>Open asset settings</button>
        </div>
      )}
    </div>
  );
}

export function ImportReviewDialog({
  preview,
  onCancel,
  onImported,
}: {
  preview: ImportPreview;
  onCancel: () => void;
  onImported: (collection: Collection) => void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const nameInput = useRef<HTMLInputElement>(null);
  const [name, setName] = useState(
    preview.filename.replace(/\.[^.]+$/, "").slice(0, 60) ||
      `${preview.review.gameName} playthrough`,
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const { review } = preview;
  useEffect(() => {
    dialog.current?.showModal();
    nameInput.current?.focus();
    return () => dialog.current?.close();
  }, []);
  async function cancel() {
    if (busy) return;
    setBusy(true);
    setError("");
    try {
      await cancelSaveImport(preview.token);
      onCancel();
    } catch (e) {
      setError(String(e));
    } finally {
      setBusy(false);
    }
  }
  async function commit(event: FormEvent) {
    event.preventDefault();
    if (busy || preview.duplicate || !validBoxName(name)) return;
    setBusy(true);
    setError("");
    try {
      onImported(await confirmSaveImport(preview.token, name.trim()));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <dialog
      ref={dialog}
      className="import-dialog"
      aria-label="Review save import"
      onCancel={(e) => {
        e.preventDefault();
        void cancel();
      }}
    >
      <div className="dialog-title">
        <h2>Import a playthrough</h2>
        <button disabled={busy} aria-label="Cancel import" onClick={cancel}>
          <X size={18} />
        </button>
      </div>
      <div className="import-file">
        <FileCheck2 size={25} />
        <div>
          <strong>{review.gameName}</strong>
          <p>
            {review.platform} · {review.format} · {preview.filename}
          </p>
        </div>
        <span className="status-label">
          <Check size={14} /> Checksum passed
        </span>
      </div>
      <dl className="import-facts">
        <div>
          <dt>Trainer</dt>
          <dd>{review.trainer || "Unavailable"}</dd>
        </div>
        <div>
          <dt>Play time</dt>
          <dd>{review.playTime}</dd>
        </div>
        <div>
          <dt>Boxed Pokémon</dt>
          <dd>
            {review.boxed} in {review.boxCount} boxes
          </dd>
        </div>
      </dl>
      <form onSubmit={commit}>
        <label className="form-label">
          Playthrough name
          <input
            ref={nameInput}
            maxLength={60}
            value={name}
            disabled={busy}
            onChange={(e) => setName(e.target.value)}
            placeholder="e.g. My Hoenn journey"
          />
        </label>
        <div className="import-policy">
          <ShieldCheck size={18} />
          <div>
            <strong>Keep an exact managed copy</strong>
            <p>
              Your original file stays untouched. Atlas stores the save and an
              initial backup record locally. Pokémon remain in the save; none
              are deposited.
            </p>
          </div>
        </div>
        {review.invalidRecords > 0 && (
          <div role="alert" className="dialog-error">
            {review.invalidRecords} boxed{" "}
            {review.invalidRecords === 1 ? "record needs" : "records need"}{" "}
            review. Original bytes will be preserved; these records are not
            transferable.
          </div>
        )}
        {preview.duplicate && (
          <div role="alert" className="dialog-error">
            This exact save is already in your library. No duplicate copy will
            be added.
          </div>
        )}
        {error && (
          <div role="alert" className="dialog-error">
            {error}
          </div>
        )}
        <details className="import-technical">
          <summary>Validation & storage details</summary>
          <p>
            Generation {review.generation} · {review.language} · version{" "}
            {review.versionCode} · {review.nativeCapacity.toLocaleString()}{" "}
            native PC slots · species ceiling {review.maxSpecies}
          </p>
          {review.pokedexSeen !== null && (
            <p>
              Pokédex: {review.pokedexSeen} seen · {review.pokedexCaught ?? 0}{" "}
              caught
            </p>
          )}
          <p>
            <strong>{review.supportState.replaceAll("-", " ")}</strong>.{" "}
            {review.evidence}
          </p>
          <p>{review.limitations}</p>
          <p>
            A valid checksum does not prove legitimate gameplay, provenance,
            legality, or safe transfer compatibility. Native save writes remain
            disabled.
          </p>
          <p>
            The initial backup shares the immutable original snapshot in the
            collection database. It is not a separate disk or disaster-recovery
            copy.
          </p>
          <p>{review.byteLength.toLocaleString()} bytes · SHA-256</p>
          <code>{review.hash}</code>
        </details>
        <div className="dialog-actions">
          <button type="button" onClick={cancel} disabled={busy}>
            Cancel
          </button>
          <button
            className="primary"
            disabled={busy || preview.duplicate || !validBoxName(name)}
          >
            {busy ? (
              <>
                <LoaderCircle size={15} className="spin" /> Importing…
              </>
            ) : (
              "Import managed copy"
            )}
          </button>
        </div>
      </form>
    </dialog>
  );
}

export function SaveBrowser({
  save,
  onBack,
  onOpenAssets = () => {},
  onCollectionChanged = () => {},
  performanceMode = "balanced",
}: {
  save: Save;
  onBack: () => void;
  onOpenAssets?: () => void;
  onCollectionChanged?: (collection: Collection) => void;
  performanceMode?: "balanced" | "battery";
}) {
  const [detail, setDetail] = useState<SaveDetail>();
  const [error, setError] = useState("");
  const [boxIndex, setBoxIndex] = useState(0);
  const [selected, setSelected] = useState<BoxedPokemon>();
  const [attempt, setAttempt] = useState(0);
  const [depositing, setDepositing] = useState(false);
  const [depositPreview, setDepositPreview] = useState<DepositPreview>();
  const [depositError, setDepositError] = useState("");
  useEffect(() => {
    let active = true;
    setDetail(undefined);
    setSelected(undefined);
    setError("");
    request<SaveDetail>("save_detail", { id: save.id })
      .then((value) => {
        if (active) setDetail(value);
      })
      .catch((e) => {
        if (active) setError(String(e));
      });
    return () => {
      active = false;
    };
  }, [save.id, attempt]);
  const box = detail?.review.boxes[boxIndex];
  function changeBox(index: number) {
    setBoxIndex(index);
    setSelected(undefined);
  }
  async function depositSelected() {
    if (!selected || !detail || depositing || !selected.checksumValid) return;
    setDepositing(true);
    setError("");
    setDepositError("");
    try {
      setDepositPreview(await request<DepositPreview>("preview_deposit", {
        saveId: save.id,
        sourceBox: boxIndex,
        sourceSlot: selected.slot,
        expectedHash: detail.review.hash,
      }));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setDepositing(false);
    }
  }
  async function applyDeposit() {
    if (!depositPreview || depositing) return;
    setDepositing(true);
    setDepositError("");
    try {
      const { operationId, saveId, sourceBox, sourceSlot, expectedHash, boxId, slot } = depositPreview;
      const collection = await request<Collection>("deposit_pokemon", {
        operationId, saveId, sourceBox, sourceSlot, expectedHash, boxId, slot,
      });
      setDepositPreview(undefined);
      onCollectionChanged(collection);
      setSelected(undefined);
      setAttempt((value) => value + 1);
    } catch (e) {
      setDepositError(e instanceof Error ? e.message : String(e));
    } finally {
      setDepositing(false);
    }
  }
  return (
    <section className="page-content save-browser">
      {depositPreview && <DepositReview preview={depositPreview} busy={depositing} error={depositError}
        onApply={applyDeposit} onCancel={() => {
          setDepositPreview(undefined);
          if (depositError) { setSelected(undefined); setAttempt(value => value + 1); }
          setDepositError("");
        }} />}
      <button
        className="text-button back-button"
        data-gamepad-back
        onClick={onBack}
      >
        <ArrowLeft size={15} /> All games
      </button>
      <div className="page-heading">
        <div>
          <h1>{save.name}</h1>
          <p>
            {detail?.review.gameName ?? save.game} ·{" "}
            {save.trainer || "Trainer unavailable"}
          </p>
        </div>
        <span className="status-label">
          <ShieldCheck size={16} /> Managed working copy
        </span>
      </div>
      {error ? (
        <div role="alert" className="error-banner">
          <Info size={18} />
          <span>{error}</span>
          <button onClick={() => setAttempt(attempt + 1)}>Try again</button>
        </div>
      ) : !detail ? (
        <p role="status">Reading saved boxes…</p>
      ) : (
        <>
          <div className="save-summary">
            <span>
              Trainer ID <strong>{detail.review.trainerId}</strong>
            </span>
            <span>
              Play time <strong>{detail.review.playTime}</strong>
            </span>
            <span>
              <strong>{detail.review.boxed}</strong> /{" "}
              {detail.review.nativeCapacity} boxed slots
            </span>
            {detail.review.pokedexSeen !== null && (
              <span>
                Pokédex{" "}
                <strong>{detail.review.pokedexCaught ?? 0} caught</strong>
              </span>
            )}
          </div>
          {detail.review.invalidRecords > 0 && (
            <div role="alert" className="error-banner">
              {detail.review.invalidRecords} boxed records need review. No
              records have been repaired or transferred.
            </div>
          )}
          <div className="save-box-layout">
            <div className="native-box">
              <div className="native-box-toolbar">
                <button
                  aria-label="Previous save box"
                  disabled={boxIndex === 0}
                  onClick={() => changeBox(boxIndex - 1)}
                >
                  <ChevronLeft size={16} />
                </button>
                <select
                  aria-label="Save box"
                  value={boxIndex}
                  onChange={(e) => changeBox(Number(e.target.value))}
                >
                  {detail.review.boxes.map((b) => (
                    <option key={b.index} value={b.index}>
                      {b.name || `Box ${b.index + 1}`}
                    </option>
                  ))}
                </select>
                <button
                  aria-label="Next save box"
                  disabled={boxIndex === detail.review.boxCount - 1}
                  onClick={() => changeBox(boxIndex + 1)}
                >
                  <ChevronRight size={16} />
                </button>
              </div>
              <div
                className="slot-grid native-slot-grid"
                style={{
                  gridTemplateColumns: `repeat(${Math.min(6, detail.review.slotsPerBox)}, minmax(0, 1fr))`,
                }}
                aria-label="Imported save box"
              >
                {Array.from(
                  { length: detail.review.slotsPerBox },
                  (_, slot) => {
                    const pokemon = box?.pokemon.find((p) => p.slot === slot);
                    const columns = Math.min(6, detail.review.slotsPerBox);
                    return (
                      <button
                        key={slot}
                        aria-label={
                          pokemon
                            ? `${pokemon.speciesName}, slot ${slot + 1}`
                            : `Empty save slot ${slot + 1}`
                        }
                        aria-pressed={!!pokemon && selected?.slot === slot}
                        className={`slot native-slot ${pokemon && selected?.slot === slot ? "active" : ""}`}
                        onClick={() => setSelected(pokemon)}
                        onKeyDown={(e) => {
                          const delta = (
                            {
                              ArrowRight: 1,
                              ArrowLeft: -1,
                              ArrowDown: columns,
                              ArrowUp: -columns,
                            } as Record<string, number>
                          )[e.key];
                          if (delta !== undefined) {
                            e.preventDefault();
                            const next = Math.max(
                              0,
                              Math.min(
                                detail.review.slotsPerBox - 1,
                                slot + delta,
                              ),
                            );
                            (
                              e.currentTarget.parentElement?.children[
                                next
                              ] as HTMLElement
                            ).focus();
                            setSelected(
                              box?.pokemon.find((p) => p.slot === next),
                            );
                          }
                        }}
                      >
                        {pokemon ? (
                          <>
                            <small className="sprite-number">
                              {pokemon.checksumValid
                                ? `#${String(pokemon.species).padStart(3, "0")}`
                                : "REVIEW"}
                            </small>
                            <PokemonSprite pokemon={pokemon} />
                            {pokemon.shiny && (
                              <small className="shiny-mark" aria-label="Shiny">
                                ✦
                              </small>
                            )}
                          </>
                        ) : (
                          <span />
                        )}
                      </button>
                    );
                  },
                )}
              </div>
              <p className="native-box-caption">
                {box?.pokemon.length ?? 0} / {detail.review.slotsPerBox}{" "}
                occupied · Exact local sprites are used when installed;
                unavailable forms remain labeled
              </p>
            </div>
            <aside className="native-inspector">
              {selected ? (
                <>
                  <div className="pokemon-title">
                    <div>
                      <span className="eyebrow">Selected Pokémon</span>
                      <h2>
                        {selected.checksumValid
                          ? selected.isEgg
                            ? "Egg"
                            : selected.speciesName
                          : "Record needs review"}
                      </h2>
                    </div>
                    {selected.checksumValid && (
                      <div className="pokemon-meta">
                        <span>Lv. {selected.level}</span>
                        {selected.form > 0 && <span>Form {selected.form}</span>}
                        {selected.shiny && (
                          <span className="shiny-pill">Shiny ✦</span>
                        )}
                      </div>
                    )}
                  </div>
                  {selected.checksumValid && !selected.isEgg && (
                    <PokemonViewer
                      pokemon={selected}
                      onOpenAssets={onOpenAssets}
                      performanceMode={performanceMode}
                    />
                  )}{" "}
                  {selected.checksumValid ? (
                    <dl className="save-details">
                      <dt>Nickname</dt>
                      <dd>{selected.nickname || "—"}</dd>
                      <dt>Gender</dt>
                      <dd>
                        {["Male", "Female", "Genderless"][selected.gender] ??
                          "Unknown"}
                      </dd>
                      <dt>Location</dt>
                      <dd>
                        Box {boxIndex + 1} · Slot {selected.slot + 1}
                      </dd>
                    </dl>
                  ) : (
                    <p>
                      Checksum or species validation failed. Native bytes are
                      preserved without repair.
                    </p>
                  )}
                  {selected.checksumValid && detail.review.format === "SAV3E" && detail.review.game === "emerald" && (
                    <button
                      className="primary deposit-button"
                      disabled={depositing}
                      onClick={depositSelected}
                    >
                      {depositing ? (
                        <>
                          <LoaderCircle size={15} className="spin" /> Preparing…
                        </>
                      ) : (
                        "Store in Atlas"
                      )}
                    </button>
                  )}
                  {(detail.review.format !== "SAV3E" || detail.review.game !== "emerald") &&
                    <p>Deposits for this format await verification. This save is available for read-only inspection.</p>}
                  <p className="ownership-note">
                    A deposit removes this record from Atlas’s managed working
                    copy, places its lossless native record in your collection,
                    and retains the immutable initial backup. Your original disk
                    file is never changed.
                  </p>
                </>
              ) : (
                <div className="inspector-welcome">
                  <span className="eyebrow">Inspector</span>
                  <h2>Select a Pokémon</h2>
                  <p>Choose a boxed Pokémon to inspect or store it in Atlas.</p>
                </div>
              )}
            </aside>
          </div>
          <details className="save-backups">
            <summary>Compatibility, backup & source details</summary>
            <dl className="save-details">
              <dt>Game</dt>
              <dd>{detail.review.gameName}</dd>
              <dt>Platform / format</dt>
              <dd>
                {detail.review.platform} · {detail.review.format}
              </dd>
              <dt>Native identity</dt>
              <dd>
                Generation {detail.review.generation} · {detail.review.context}{" "}
                · version {detail.review.versionCode} · {detail.review.language}
              </dd>
              <dt>Native limits</dt>
              <dd>
                {detail.review.boxCount} boxes · {detail.review.slotsPerBox}{" "}
                slots each · species through {detail.review.maxSpecies}
              </dd>
              {detail.review.pokedexSeen !== null && (
                <>
                  <dt>Pokédex</dt>
                  <dd>
                    {detail.review.pokedexSeen} seen ·{" "}
                    {detail.review.pokedexCaught ?? 0} caught
                  </dd>
                </>
              )}
              <dt>Read status</dt>
              <dd>{detail.review.supportState.replaceAll("-", " ")}</dd>
              <dt>Source filename</dt>
              <dd>
                {save.sourceFilename || "Not recorded in earlier version"}
              </dd>
              <dt>Storage</dt>
              <dd>Exact native bytes in your local collection database</dd>
              <dt>Imported</dt>
              <dd>{new Date(save.importedAt).toLocaleString()}</dd>
              <dt>SHA-256</dt>
              <dd className="hash">{save.hash}</dd>
            </dl>
            <p className="small">{detail.review.limitations}</p>
            {detail.backups.map((b) => (
              <p key={b.id}>
                <ShieldCheck size={14} /> {b.reason} ·{" "}
                {new Date(b.createdAt).toLocaleString()}
              </p>
            ))}
            <p className="small">
              Backup records reference immutable native snapshots. Export a
              complete verified Atlas collection backup from Settings; native
              save restoration remains unavailable.
            </p>
          </details>
        </>
      )}
    </section>
  );
}
