namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// The running mod's settings, editor and runtime, held where code without a game reference
    /// can reach them. The mod's <c>Mod</c> class sets <see cref="Runtime"/> as it is switched on and off.
    /// </summary>
    public static class ModState
    {
        private static ModSettings _settingsCache;
        private static FeelEditor _editorCache;

        public static ModRuntime Runtime { get; set; }

        public static ModSettings Settings
        {
            get { return Runtime != null ? Runtime.Settings : EnsureSettings(); }
        }

        public static FeelEditor Editor
        {
            get { return EnsureEditor(); }
        }

        /// <summary>Loads settings from disk the first time; the same object afterwards.</summary>
        public static ModSettings EnsureSettings()
        {
            if (_settingsCache == null)
            {
                if (FeelEditor.ActiveStore == null)
                {
                    FeelEditor.ActiveStore = new SettingsStore(SettingsStore.DefaultPath());
                }

                _settingsCache = FeelEditor.ActiveStore.LoadOrFactory();
            }

            return _settingsCache;
        }

        public static FeelEditor EnsureEditor()
        {
            if (Runtime != null && Runtime.Editor != null)
            {
                return Runtime.Editor;
            }

            if (_editorCache == null)
            {
                ModSettings settings = EnsureSettings();
                _editorCache = new FeelEditor(settings, FeelEditor.ActiveStore);
            }

            return _editorCache;
        }

        /// <summary>A fresh editor over the loaded settings, replacing the cached one.</summary>
        public static FeelEditor NewEditor()
        {
            _editorCache = new FeelEditor(EnsureSettings(), FeelEditor.ActiveStore);
            return _editorCache;
        }

        /// <summary>Drops the runtime and both caches (the mod was switched off).</summary>
        public static void Clear()
        {
            Runtime = null;
            _settingsCache = null;
            _editorCache = null;
        }
    }
}
