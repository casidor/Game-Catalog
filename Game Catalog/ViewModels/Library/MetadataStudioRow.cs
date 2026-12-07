using CommunityToolkit.Mvvm.ComponentModel;
using Game_Catalog.Models;
using Game_Catalog.Services;
using System.Collections.Generic;
using System.Linq;

namespace Game_Catalog.ViewModels
{
    /// <summary> A developer from IGDB on the comparison page: our studio if it exists, otherwise a new one to add. </summary>
    public sealed partial class StudioOption : ObservableObject
    {
        public IgdbDeveloper Developer { get; }

        /// <summary> Our studio; null until it is added to the studios. </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Text), nameof(IsNew))]
        private Studio? _studio;

        [ObservableProperty]
        private bool _isSelected;

        public string Text => Studio?.StudioName ?? $"{Developer.Name} (нова)";

        /// <summary> True while the studio does not exist yet: it cannot be chosen before it is added. </summary>
        public bool IsNew => Studio == null;

        public StudioOption(IgdbDeveloper developer, Studio? studio)
        {
            Developer = developer;
            _studio = studio;
        }
    }

    /// <summary> The developer studio on the comparison page: the one in the form or one of the IGDB developers. </summary>
    public sealed partial class MetadataStudioRow : ObservableObject
    {
        /// <summary> Name of the studio in the form, or a dash. </summary>
        public string CurrentText { get; }

        public IReadOnlyList<StudioOption> Options { get; }

        [ObservableProperty]
        private bool _useCurrent;

        public MetadataStudioRow(Studio? current, IReadOnlyList<StudioOption> options)
        {
            CurrentText = current?.StudioName ?? "—";
            Options = options;

            // The new value is preferred, but only an existing studio can be chosen
            var first = options.FirstOrDefault(o => !o.IsNew);
            if (first != null)
                first.IsSelected = true;
            else
                _useCurrent = true;
        }

        /// <summary> The chosen IGDB studio, or null if the one in the form is kept. </summary>
        public Studio? Chosen() =>
            UseCurrent ? null : Options.FirstOrDefault(o => o.IsSelected)?.Studio;
    }
}
