// Player guide for Trackpad Camera Control, published to GitHub Pages.
// Pages are synced from ../docs/client (the single source) by scripts/sync-docs.mjs.
import { defineConfig } from "astro/config";
import starlight from "@astrojs/starlight";

export default defineConfig({
    site: "https://betsalel-williamson.github.io",
    base: "/CSL-TrackpadCameraControl",
    integrations: [
        starlight({
            title: "Trackpad Camera Control",
            description: "Player guide for the Cities: Skylines trackpad camera mod",
            social: [
                {
                    icon: "github",
                    label: "GitHub",
                    href: "https://github.com/betsalel-williamson/CSL-TrackpadCameraControl",
                },
            ],
            // The install button in the header: beside the social icons on wide screens, beside search
            // on narrow ones (src/components/InstallButton.astro).
            components: {
                Header: "./src/components/Header.astro",
                SocialIcons: "./src/components/SocialIcons.astro",
            },
            sidebar: [
                { label: "Welcome", link: "/" },
                {
                    label: "Getting started",
                    items: ["about-this-guide", "install-and-first-run"],
                },
                {
                    label: "Tuning",
                    items: ["feel-presets", "options-and-hot-tuning"],
                },
                { label: "Reference", items: ["personas"] },
            ],
        }),
    ],
});
