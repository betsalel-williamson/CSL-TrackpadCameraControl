// Writes the release's text files for the zip: the Steam Workshop text (from
// docs/developer/workshop-storefront.md) and the release notes (this version's CHANGELOG.md
// section, then the known issues from the player guide's "What's new" page).
// Usage: node scripts/release-texts.mjs VERSION OUT_DIR
// OUT_DIR gets RELEASE-NOTES.md and Steam/*.txt; fails if any text is missing for VERSION.
import { readFileSync, writeFileSync, mkdirSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const [version, out] = process.argv.slice(2);
if (!version || !out) {
    console.error("Usage: node scripts/release-texts.mjs VERSION OUT_DIR");
    process.exit(1);
}
const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const read = (path) => readFileSync(join(root, path), "utf8");
const storefront = read("docs/developer/workshop-storefront.md");
const changelog = read("CHANGELOG.md");
const whatsNew = read("docs/client/whats-new.md");

// The lines under a heading, up to the next heading of the same or a higher level.
function section(text, heading) {
    const lines = text.split("\n");
    const start = lines.findIndex((l) => l.trim() === heading);
    if (start < 0) throw new Error(`No "${heading}" heading`);
    const level = heading.match(/^#+/)[0].length;
    const rest = lines.slice(start + 1);
    const end = rest.findIndex((l) => {
        const m = l.match(/^(#+) /);
        return m && m[1].length <= level;
    });
    return (end < 0 ? rest : rest.slice(0, end)).join("\n");
}

// The first ```text block in a storefront section.
function textBlock(heading) {
    const m = section(storefront, heading).match(/```text\n([\s\S]*?)\n```/);
    if (!m) throw new Error(`No text block under "${heading}"`);
    return m[1] + "\n";
}

const steam = join(out, "Steam");
mkdirSync(steam, { recursive: true });
const files = {
    "title.txt": textBlock("## Title"),
    "short-description.txt": textBlock("## Short description"),
    "workshop-page-description.txt": textBlock("## Workshop long description"),
    "change-note.txt": textBlock(`### ${version}`),
    "tags.txt":
        section(storefront, "## Tags and SEO keywords")
            .split("\n")
            .find((l) => l.startsWith("`"))
            .match(/`[^`]+`/g)
            .map((t) => t.slice(1, -1))
            .join("\n") + "\n",
};
if (!files["workshop-page-description.txt"].startsWith(`Version ${version}`))
    throw new Error(`The Workshop page description is not for ${version}`);
if (!whatsNew.startsWith(`# What's new in ${version}`))
    throw new Error(`docs/client/whats-new.md is not for ${version}`);
for (const [name, body] of Object.entries(files)) writeFileSync(join(steam, name), body);

const notes = section(changelog, `## ${version}`).trim();
if (!notes) throw new Error(`CHANGELOG.md has no ${version} section`);
// Links between guide pages mean nothing outside the guide: keep their text only.
const known = section(whatsNew, "## Known issues")
    .trim()
    .replace(/\[([^\]]+)\]\(\.\/[^)]+\)/g, "$1");
if (!known) throw new Error("docs/client/whats-new.md has no known issues");
writeFileSync(
    join(out, "RELEASE-NOTES.md"),
    `# Trackpad Camera Control ${version}\n\n${notes}\n\n## Known issues\n\n${known}\n`,
);
