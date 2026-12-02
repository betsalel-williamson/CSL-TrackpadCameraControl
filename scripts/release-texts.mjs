// Writes the release's text files for the zip: the Steam Workshop text (from
// docs/developer/workshop-storefront.md) and the release notes (the player guide's "What's new" page
// for this version, known issues included).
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

// The Workshop page shows Steam's own markup, and pasted plain text loses its shape there. Turn
// the storefront's plain text into that markup: a line standing over a list becomes a heading,
// "•" lines a list, "1." lines a numbered list, and an indented line joins the item above it.
function steamMarkup(plain) {
    const bullet = /^• /;
    const numbered = /^\d+\. /;
    const isItem = (l) => bullet.test(l) || numbered.test(l) || /^\s+\S/.test(l);
    return (
        plain
            .trim()
            .split(/\n\s*\n/)
            .map((block, index) => {
                const lines = block.split("\n");
                const out = [];
                let rest = lines;
                if (lines.length > 1 && !isItem(lines[0]) && lines.slice(1).every(isItem)) {
                    out.push(`[h2]${lines[0]}[/h2]`);
                    rest = lines.slice(1);
                } else if (index === 0) {
                    return `[b]${lines.join(" ")}[/b]`;
                }
                if (!rest.every(isItem)) return [...out, ...rest].join("\n");
                const tag = numbered.test(rest[0]) ? "olist" : "list";
                const items = [];
                for (const l of rest) {
                    if (/^\s+\S/.test(l)) items[items.length - 1] += " " + l.trim();
                    else items.push(l.replace(bullet, "").replace(numbered, ""));
                }
                return [...out, `[${tag}]`, ...items.map((i) => `[*]${i}`), `[/${tag}]`].join("\n");
            })
            .join("\n\n") + "\n"
    );
}

const steam = join(out, "Steam");
mkdirSync(steam, { recursive: true });
const files = {
    "title.txt": textBlock("## Title"),
    "short-description.txt": textBlock("## Short description"),
    // One line, for the game's Update dialog: its description box keeps no line breaks.
    "update-dialog-description.txt": textBlock("## Short description"),
    // For the description box on the item's Steam page, in Steam's markup.
    "workshop-page-description.txt": steamMarkup(textBlock("## Workshop long description")),
    "change-note.txt": textBlock(`### ${version}`),
    "tags.txt":
        section(storefront, "## Tags and SEO keywords")
            .split("\n")
            .find((l) => l.startsWith("`"))
            .match(/`[^`]+`/g)
            .map((t) => t.slice(1, -1))
            .join("\n") + "\n",
};
if (!files["workshop-page-description.txt"].startsWith(`[b]Version ${version}`))
    throw new Error(`The Workshop page description is not for ${version}`);
if (!whatsNew.startsWith(`# What's new in ${version}`))
    throw new Error(`docs/client/whats-new.md is not for ${version}`);
for (const [name, body] of Object.entries(files)) writeFileSync(join(steam, name), body);

if (!section(changelog, `## ${version}`).trim())
    throw new Error(`CHANGELOG.md has no ${version} section`);

// The release notes are the player guide's What's new page: its opening paragraph, then New,
// Changed, Fixed and Known issues. Links between guide pages point at the published guide.
const guide = "https://betsalel-williamson.github.io/CSL-TrackpadCameraControl/";
const toSite = (text) =>
    text.replace(
        /\]\(\.\/([a-z0-9-]+)\.md(#[^)]*)?\)/g,
        (_, slug, hash = "") => `](${guide}${slug}/${hash})`,
    );
const intro = whatsNew.split("\n").slice(1).join("\n").split(/^## /m)[0].trim();
const parts = ["New", "Changed", "Fixed", "Known issues"].map((name) => {
    const body = section(whatsNew, `## ${name}`).trim();
    if (!body) throw new Error(`docs/client/whats-new.md has no "${name}" section`);
    return `## ${name}\n\n${body}`;
});
writeFileSync(
    join(out, "RELEASE-NOTES.md"),
    toSite(`${intro}\n\nPlayer guide: ${guide}\n\n${parts.join("\n\n")}\n`),
);
