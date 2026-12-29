using System;
using System.Collections.Generic;
using Timberborn.DropdownSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace TimberbornBetterStatistics
{
    // A label and a list to choose one of, made with the game's own dropdown. Label and list keep their width whatever is
    // picked, so nothing beside them moves. The label is bright while something other than the first text is picked.
    public sealed partial class StatisticsWindow
    {
        private sealed class Choice
        {
            internal VisualElement Root;
            private readonly StatisticsWindow _window;
            private readonly Label _caption;
            private readonly Dropdown _list;
            private readonly Button _button;    // when the game's list can't be used
            private Choices _choices;

            internal Choice(StatisticsWindow window, string label, float labelWidth)
            {
                _window = window;
                Root = Row();
                Root.style.height = 30;
                _caption = Text(label, Muted, labelWidth);
                _caption.style.flexShrink = 0;
                _caption.style.whiteSpace = WhiteSpace.NoWrap;
                _caption.style.overflow = Overflow.Hidden;
                _caption.style.textOverflow = TextOverflow.Ellipsis;
                Root.Add(_caption);
                try
                {
                    // The loader has already initialized it; doing so again would open and close the list at one click.
                    var element = window._loader.LoadVisualElement("Game/BatchControl/DropdownBatchControlRowItem");
                    _list = element.Q<Dropdown>("Dropdown") ?? throw new InvalidOperationException("No Dropdown in its template.");
                    element.style.height = 30;
                    element.style.paddingLeft = element.style.paddingRight = element.style.paddingTop = element.style.paddingBottom = 0;
                    foreach (var part in new VisualElement[] { element, _list })
                    {
                        part.style.flexGrow = 1;
                        part.style.flexShrink = 1;
                        part.style.flexBasis = 0;
                        part.style.minWidth = 0;
                    }
                    Root.Add(element);
                }
                catch (Exception e)
                {
                    Log.Warning("The game's list could not be used; a button takes its place. " + e);
                    _list = null;
                    _button = window.TextButton(string.Empty, () => { _choices.Next(); Refresh(); });
                    _button.style.flexGrow = 1;
                    Root.Add(_button);
                }
            }

            // Sets what can be picked. The list is built when it is opened.
            internal void Offer(IEnumerable<string> texts, Func<int> get, Action<int> set)
            {
                _choices = new Choices(texts, get, index => { set(index); ShowPicked(); });
                if (_list != null) _window._dropdowns.SetItems(_list, _choices);
                Refresh();
            }

            // After the pick was changed from outside.
            internal void Refresh()
            {
                if (_list != null) _list.UpdateSelectedValue();
                else _button.text = _choices.GetValue();
                ShowPicked();
            }

            internal void Enable(bool on)
            {
                Root.SetEnabled(on);
                Root.style.opacity = on ? 1 : 0.45f;
            }

            private void ShowPicked() => _caption.style.color = _choices.Index > 0 ? Gold : Muted;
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

            internal int Index => Mathf.Clamp(_get(), 0, _items.Count - 1);

            internal void Next() => _set((Index + 1) % _items.Count);

            public string GetValue() => _items[Index];

            public void SetValue(string value)
            {
                int index = _items.IndexOf(value);
                if (index >= 0 && index != _get()) _set(index);
            }
        }
    }
}
