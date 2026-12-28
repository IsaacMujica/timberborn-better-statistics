using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.DropdownSystem;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // A list to choose one of, made with the game's own dropdown.
    public sealed partial class StatisticsWindow
    {
        private VisualElement Choice(string label, float width, IReadOnlyList<string> texts, Func<int> get, Action<int> set)
        {
            var row = Row();
            var caption = Text(label, Muted);
            caption.style.marginLeft = 4;
            caption.style.marginRight = 3;
            row.Add(caption);
            var provider = new Choices(texts, get, set);
            try
            {
                // The loader has already initialized it; doing so again would open and close the list at one click.
                var element = _loader.LoadVisualElement("Game/BatchControl/DropdownBatchControlRowItem");
                element.style.width = width;
                _dropdowns.SetItems(element.Q<Dropdown>("Dropdown"), provider);
                row.Add(element);
            }
            catch (Exception e)
            {
                Log.Warning("The game's list could not be used; a button takes its place. " + e);
                Button button = null;
                button = TextButton(provider.GetValue(), () =>
                {
                    set((get() + 1) % texts.Count);
                    button.text = provider.GetValue();
                });
                row.Add(button);
            }
            return row;
        }

        // The game tells the items apart by their text, so a repeated one gets a number.
        private sealed class Choices : IDropdownProvider
        {
            private readonly List<string> _items = new List<string>();
            private readonly Func<int> _get;
            private readonly Action<int> _set;

            internal Choices(IEnumerable<string> texts, Func<int> get, Action<int> set)
            {
                _get = get;
                _set = set;
                foreach (var text in texts)
                {
                    var item = text;
                    for (int i = 2; _items.Contains(item); i++) item = text + " (" + i + ")";
                    _items.Add(item);
                }
            }

            public IReadOnlyList<string> Items => _items;

            public string GetValue() => _items[Math.Max(0, Math.Min(_items.Count - 1, _get()))];

            public void SetValue(string value)
            {
                int index = _items.IndexOf(value);
                if (index >= 0 && index != _get()) _set(index);
            }
        }
    }
}
