using MosaicShell.Core.Modules.Tessera;

namespace MosaicShell.Core.Modules.Settings
{
    /// <summary>A titled group of rows on a module page.</summary>
    public sealed record SettingSection(string Title, IReadOnlyList<SettingRow> Rows);

    /// <summary>
    /// A module's page as sections of typed rows, bound to its settings class. The Hub draws any schema with one view;
    /// a module adds rows here instead of adding Host code.
    /// </summary>
    public sealed class ModuleSettingsSchema
    {
        private readonly Func<object> _load;
        private readonly Action<object> _save;
        private readonly Dictionary<string, SettingRow> _byKey;

        internal ModuleSettingsSchema(string moduleId, IReadOnlyList<SettingSection> sections, Func<object> load, Action<object> save)
        {
            ModuleId = moduleId;
            Sections = sections;
            _load = load;
            _save = save;
            _byKey = sections.SelectMany(s => s.Rows).ToDictionary(r => r.Key, StringComparer.Ordinal);
        }

        public string ModuleId { get; }

        public IReadOnlyList<SettingSection> Sections { get; }

        /// <summary>Every row, in page order.</summary>
        public IEnumerable<SettingRow> Rows => Sections.SelectMany(s => s.Rows);

        /// <exception cref="KeyNotFoundException">No row has that key.</exception>
        public SettingRow Row(string key)
        {
            return _byKey.TryGetValue(key, out SettingRow? row)
                ? row
                : throw new KeyNotFoundException($"{ModuleId} has no setting row '{key}'.");
        }

        /// <summary>Loads the module's settings file (or its defaults) for reading and writing rows.</summary>
        public ModuleSettingsDocument Open()
        {
            return new ModuleSettingsDocument(this);
        }

        internal object Load()
        {
            return _load();
        }

        internal void Save(object settings)
        {
            _save(settings);
        }

        /// <summary>Starts a schema for a module whose settings are a <typeparamref name="TSettings"/>.</summary>
        public static ModuleSettingsSchemaBuilder<TSettings> For<TSettings>(string moduleId)
            where TSettings : class, new()
        {
            return new ModuleSettingsSchemaBuilder<TSettings>(moduleId);
        }
    }

    /// <summary>
    /// One open page. Every read and every change goes to the settings file, so plain rows and custom slots that
    /// change the same file never undo each other. A change is checked against its row, normalised by the row and saved
    /// at once (instant apply).
    /// </summary>
    public sealed class ModuleSettingsDocument
    {
        internal ModuleSettingsDocument(ModuleSettingsSchema schema)
        {
            Schema = schema;
        }

        public ModuleSettingsSchema Schema { get; }

        /// <exception cref="InvalidOperationException">The row is a custom slot.</exception>
        public object Get(string key)
        {
            return Schema.Row(key).Read(Schema.Load());
        }

        public T Get<T>(string key)
        {
            return (T)Get(key);
        }

        /// <summary>Whether the page shows <paramref name="row"/> with the settings as they are.</summary>
        public bool IsShown(SettingRow row)
        {
            return (row.VisibleWhen is not string key || Get<bool>(key))
                && row.ShownFor?.Invoke(Schema.Load()) != false;
        }

        /// <summary>Why <paramref name="row"/> would change nothing with the settings as they are, or null when it does.</summary>
        public string? WhyUnused(SettingRow row)
        {
            return row.WhyUnused?.Invoke(Schema.Load());
        }

        /// <summary>
        /// The options of <paramref name="row"/> that do not go with the other settings, each with the reason. They cannot
        /// be chosen until those settings change.
        /// </summary>
        public IReadOnlyDictionary<string, string> WhyNot(SettingRow row)
        {
            Dictionary<string, string> reasons = [];
            if (row.WhyNot is not null)
            {
                object settings = Schema.Load();
                foreach (SettingOption option in row.Options)
                {
                    if (row.WhyNot(settings, option.Value) is string why)
                    {
                        reasons[option.Value] = why;
                    }
                }
            }

            return reasons;
        }

        /// <summary>Writes one row and saves the file.</summary>
        /// <exception cref="ArgumentException">The value is the wrong type for the row, not one of a choice's options, or an option that does not go with the other settings.</exception>
        /// <exception cref="InvalidOperationException">The row is a custom slot.</exception>
        public void Set(string key, object value)
        {
            SettingRow row = Schema.Row(key);
            object settings = Schema.Load();
            object fits = Checked(row, value);
            if (fits is string option && row.WhyNot?.Invoke(settings, option) is string why)
            {
                throw new ArgumentException($"{row.Label}: {option} cannot be used ({why}).", nameof(value));
            }

            row.Write(settings, fits);
            Schema.Save(settings);
        }

        /// <summary>Lets custom slot <paramref name="key"/> change the settings, then saves the file.</summary>
        /// <exception cref="InvalidOperationException">The row is not a custom slot.</exception>
        public void Update<T>(string key, Action<T> change)
            where T : class
        {
            if (Schema.Row(key).Kind != SettingKind.Custom)
            {
                throw new InvalidOperationException($"{key} is not a custom slot; use Set.");
            }

            T settings = (T)Schema.Load();
            change(settings);
            Schema.Save(settings);
        }

        private static object Checked(SettingRow row, object value)
        {
            switch (row.Kind)
            {
                case SettingKind.Toggle when value is bool:
                case SettingKind.Hotkey or SettingKind.Style or SettingKind.Picture when value is string:
                case SettingKind.TextList when value is IReadOnlyList<string>:
                case SettingKind.ActionList when value is IReadOnlyList<SettingPair>:
                    return value;
                case SettingKind.Choice when value is string choice:
                    return row.Options.FirstOrDefault(o => o.Value.Equals(choice, StringComparison.OrdinalIgnoreCase))?.Value
                        ?? throw new ArgumentException($"'{choice}' is not an option of {row.Key}.", nameof(value));
                case SettingKind.Number when value is double or float or int or long or decimal:
                    double number = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
                    return Math.Clamp(number, row.Min ?? double.MinValue, row.Max ?? double.MaxValue);
                case SettingKind.Color when value is string text:
                    string color = TesseraAccentColor.NormalizeOrEmpty(text);
                    return color.Length > 0
                        ? color
                        : throw new ArgumentException($"'{text}' is not a colour such as #3FA9F5.", nameof(value));
                case SettingKind.Custom:
                    throw new InvalidOperationException($"{row.Key} is a custom slot; change it with Update.");
                default:
                    throw new ArgumentException($"{row.Key} is a {row.Kind} row; {value.GetType().Name} does not fit it.", nameof(value));
            }
        }
    }
}
