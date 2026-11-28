// Copies the PokéSprite files Atlas uses into art/pokesprite and writes art/pokesprite/map.json:
// explicit mappings from PKHeX/PKForge identifiers (species, ribbon property, origin mark, ball, item index) to files.
// Usage: node scripts/pokesprite-import.mjs <path to a pokesprite checkout>
// The checkout is read only. Re-running replaces art/pokesprite entirely.
import { execFileSync } from "node:child_process";
import { copyFileSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";

const root = resolve(import.meta.dirname, "..");
const source = resolve(process.argv[2] ?? join(root, ".local/cache/pokesprite"));
const out = join(root, "art/pokesprite");
const json = (file) => JSON.parse(readFileSync(join(source, file), "utf8"));
const revision = execFileSync("git", ["-C", source, "rev-parse", "HEAD"], { encoding: "utf8" }).trim();

rmSync(out, { recursive: true, force: true });
const copy = (from, to = from) => {
  const file = join(source, from);
  if (!existsSync(file)) throw new Error(`Missing in PokéSprite: ${from}`);
  mkdirSync(dirname(join(out, to)), { recursive: true });
  copyFileSync(file, join(out, to));
  return to;
};

// Species: base form only. PKHeX form numbers are not PokéSprite form names, so forms stay unmapped.
const species = {};
for (const [dex, entry] of Object.entries(json("data/pokemon.json"))) {
  const base = entry["gen-8"]?.forms?.$;
  if (!base) continue;
  const slug = entry.slug.eng;
  const female = !!base.has_female;
  copy(`pokemon-gen8/regular/${slug}.png`, `pokemon/${slug}.png`);
  copy(`pokemon-gen8/shiny/${slug}.png`, `pokemon/shiny/${slug}.png`);
  if (female) {
    copy(`pokemon-gen8/regular/female/${slug}.png`, `pokemon/female/${slug}.png`);
    copy(`pokemon-gen8/shiny/female/${slug}.png`, `pokemon/shiny/female/${slug}.png`);
  }
  species[Number(dex)] = female ? { slug, female } : { slug };
}

// Ribbons and marks, keyed by PKHeX ribbon property name (PKForge's RibbonEntry.Id).
const misc = json("data/misc.json");
const pkhex = readFileSync(join(root, "upstream/PKForge/external/PKHeX/PKHeX.Core/Resources/text/other/en/text_Ribbons_en.txt"), "utf8")
  .replace(/^﻿/, "").split(/\r?\n/).filter((l) => l.includes("\t")).map((l) => l.split("\t"));
const norm = (s) => s.toLowerCase().replace(/[^a-z0-9]/g, "");
const entries = [...misc.ribbon.map((e) => ["ribbon", e]), ...misc.mark.map((e) => ["mark", e])];
const named = (name, gen) => entries.find(([, e]) => e.name.eng === name && (!gen || e.files[gen]));
const CONTEST = { Cool: "Cool", Beauty: "Beauty", Cute: "Cute", Smart: "Smart", Tough: "Tough" };
const EXPLICIT = {
  RibbonChampionG3: ["Champion Ribbon", "gen-3"],
  RibbonChampionG6Hoenn: ["Hoenn Champion Ribbon"],
};
const ribbons = {};
const unmapped = [];
for (const [id, label] of pkhex) {
  let hit, gen;
  // Gen 3 save formats store each contest category as a count: 1 Normal, 2 Super, 3 Hyper, 4 Master, each held cumulatively.
  const counted = /^RibbonCountG3(Cool|Beauty|Cute|Smart|Tough)$/.exec(id);
  if (counted) {
    const tiers = {};
    ["", " Super", " Hyper", " Master"].forEach((tier, i) => {
      const [, e] = named(`${counted[1]} Ribbon${tier}`, "gen-3");
      tiers[i + 1] = { file: copy(`misc/${e.files["gen-3"]}`, `ribbon/${e.files["gen-3"].split("/").pop()}`), name: e.name.eng, description: e.description?.eng };
    });
    ribbons[id] = { name: `${counted[1]} Ribbons`, tiers };
    continue;
  }
  const contest = /^RibbonG([34])(Cool|Beauty|Cute|Smart|Tough)(Super|Hyper|Great|Ultra|Master)?$/.exec(id);
  if (contest) {
    gen = `gen-${contest[1]}`;
    hit = named(`${CONTEST[contest[2]]} Ribbon${contest[3] ? ` ${contest[3]}` : ""}`, gen);
  } else if (EXPLICIT[id]) {
    [hit, gen] = [named(...EXPLICIT[id]), EXPLICIT[id][1]];
  } else {
    // Exact name match only, after the contest families above are handled.
    const core = id.replace(/^RibbonMark/, "").replace(/^Ribbon/, "");
    const wanted = [`${label} Ribbon`, label, `${core} Ribbon`, `${core} Mark`, `${label} Mark`].map(norm);
    hit = entries.find(([kind, e]) => !/(Cool|Beauty|Cute|Smart|Tough) Ribbon( |$)/.test(e.name.eng) && wanted.includes(norm(e.name.eng)) && (kind === "mark") === id.startsWith("RibbonMark"));
  }
  if (!hit) { unmapped.push(id); continue; }
  const [kind, e] = hit;
  const file = e.files[gen] ?? e.files["gen-8"] ?? Object.values(e.files)[0];
  ribbons[id] = {
    file: copy(`misc/${file}`, `${kind}/${file.split("/").pop()}`),
    name: e.name.eng,
    ...(e.description?.eng ? { description: e.description.eng } : {}),
    ...(e.title?.eng ? { title: e.title.eng } : {}),
  };
}

// Origin marks, keyed by PKHeX's OriginMark enum names.
const ORIGIN = { GameBoy: "Game Boy Mark", Gen6Pentagon: "Pentagon Mark", Gen7Clover: "Clover Mark", GO: "GO Mark", LetsGo: "Let's Go Mark",
  Gen8Galar: "Galar Mark", Gen8Trio: "Sinnoh Mark", Gen8Arc: "Hisui Mark" };
const origins = {};
for (const [mark, name] of Object.entries(ORIGIN)) {
  const e = misc["origin-marks"].find((x) => x.name.eng === name);
  origins[mark] = { file: copy(`misc/${e.files.home}`, `origin/${e.files.home.split("/").pop()}`), name };
}

// Poké Balls, keyed by PKHeX's Ball enum value.
const BALLS = ["", "master", "ultra", "great", "poke", "safari", "net", "dive", "nest", "repeat", "timer", "luxury", "premier", "dusk", "heal", "quick",
  "cherish", "fast", "level", "lure", "heavy", "love", "friend", "moon", "sport", "dream", "beast", "strange", "hisuian-poke", "hisuian-great",
  "hisuian-ultra", "feather", "wing", "jet", "hisuian-heavy", "leaden", "gigaton", "origin"];
const balls = {};
BALLS.forEach((name, id) => { if (name) balls[id] = copy(`items/ball/${name}.png`, `ball/${name}.png`); });

// Held items, keyed by national item index (PKHeX's SpriteItem), from PokéSprite's own item-map.
const items = {};
for (const [key, path] of Object.entries(json("data/item-map.json"))) {
  if (path.startsWith("ball/") || path.startsWith("key-item/")) continue;
  const file = `items/${path}.png`;
  if (!existsSync(join(source, file))) continue;
  items[Number(key.replace("item_", ""))] = copy(file, `item/${path}.png`);
}

writeFileSync(join(out, "map.json"), JSON.stringify({
  source: "https://github.com/msikma/pokesprite", revision,
  coverage: { species: Object.keys(species).length, ribbons: Object.keys(ribbons).length, unmappedRibbons: unmapped,
    missingOrigins: ["GameBoyAdvance", "Gen9Paldea", "Gen9ZA"] },
  species, ribbons, origins, balls, items,
}, null, 1) + "\n");
copy("license.md", "LICENSE-code.md");
console.log(`PokéSprite ${revision.slice(0, 7)}: ${Object.keys(species).length} species, ${Object.keys(ribbons).length} ribbons/marks, ${Object.keys(items).length} items; unmapped ribbons: ${unmapped.join(", ")}`);
