// AppleCat, an accessible IRC client for Windows
// Copyright (C) 2026 Jeremiah Ticket
//
// This program is free software: you can redistribute it and/or modify it under
// the terms of the GNU General Public License as published by the Free Software
// Foundation, either version 3 of the License, or (at your option) any later
// version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY
// WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
// PARTICULAR PURPOSE. See the GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along with
// this program. If not, see <https://www.gnu.org/licenses/>.
//
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Automation.Text;
using System.Windows.Controls;
using System.Windows.Documents;

namespace AppleCat;

/// <summary>Text with styles that is only read. Screen readers get its blank lines as they do in the other boxes.</summary>
internal sealed class StyledText(FlowDocument document) : RichTextBox(document)
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(RichTextBox owner) : RichTextBoxAutomationPeer(owner)
    {
        public override object? GetPattern(PatternInterface patternInterface) => base.GetPattern(patternInterface) switch
        {
            ITextProvider text when patternInterface == PatternInterface.Text => new ReadText(text),
            var other => other,
        };
    }
}

/// <summary>
/// The text of a box as screen readers get it. WPF gives a blank line together with the line after
/// it, so that the next line is read twice and the blank one never. Here a blank line is only that.
/// </summary>
internal sealed class ReadText(ITextProvider text) : ITextProvider
{
    public ITextRangeProvider DocumentRange => new Range(text.DocumentRange);

    public SupportedTextSelection SupportedTextSelection => text.SupportedTextSelection;

    public ITextRangeProvider[] GetSelection() => Ours(text.GetSelection());

    public ITextRangeProvider[] GetVisibleRanges() => Ours(text.GetVisibleRanges());

    public ITextRangeProvider RangeFromChild(IRawElementProviderSimple childElement) => new Range(text.RangeFromChild(childElement));

    public ITextRangeProvider RangeFromPoint(System.Windows.Point screenLocation) => new Range(text.RangeFromPoint(screenLocation));

    private static ITextRangeProvider[] Ours(ITextRangeProvider[]? ranges) => [.. (ranges ?? []).Select(r => new Range(r))];

    private sealed class Range(ITextRangeProvider range) : ITextRangeProvider
    {
        // WPF only compares its own ranges.
        private readonly ITextRangeProvider _range = range;

        public void ExpandToEnclosingUnit(TextUnit unit)
        {
            _range.ExpandToEnclosingUnit(unit);
            if (unit != TextUnit.Line || _range.GetText(1) is not ("\r" or "\n"))
            {
                return;
            }

            // It starts with the end of a line, so there is nothing else in that line.
            var end = _range.Clone();
            end.MoveEndpointByRange(TextPatternRangeEndpoint.End, end, TextPatternRangeEndpoint.Start);
            end.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 1);
            _range.MoveEndpointByRange(TextPatternRangeEndpoint.End, end, TextPatternRangeEndpoint.End);
        }

        public ITextRangeProvider Clone() => new Range(_range.Clone());

        public bool Compare(ITextRangeProvider range) => _range.Compare(Theirs(range));

        public int CompareEndpoints(TextPatternRangeEndpoint endpoint, ITextRangeProvider targetRange, TextPatternRangeEndpoint targetEndpoint)
            => _range.CompareEndpoints(endpoint, Theirs(targetRange), targetEndpoint);

        public void MoveEndpointByRange(TextPatternRangeEndpoint endpoint, ITextRangeProvider targetRange, TextPatternRangeEndpoint targetEndpoint)
            => _range.MoveEndpointByRange(endpoint, Theirs(targetRange), targetEndpoint);

        public int MoveEndpointByUnit(TextPatternRangeEndpoint endpoint, TextUnit unit, int count) => _range.MoveEndpointByUnit(endpoint, unit, count);

        public int Move(TextUnit unit, int count)
        {
            var moved = _range.Move(unit, count);
            if (unit == TextUnit.Line && _range.GetText(1).Length > 0)
            {
                ExpandToEnclosingUnit(unit);
            }

            return moved;
        }

        public ITextRangeProvider? FindAttribute(int attribute, object value, bool backward) => Ours(_range.FindAttribute(attribute, value, backward));

        public ITextRangeProvider? FindText(string text, bool backward, bool ignoreCase) => Ours(_range.FindText(text, backward, ignoreCase));

        public object GetAttributeValue(int attribute) => _range.GetAttributeValue(attribute);

        public double[] GetBoundingRectangles() => _range.GetBoundingRectangles();

        public IRawElementProviderSimple GetEnclosingElement() => _range.GetEnclosingElement();

        public string GetText(int maxLength) => _range.GetText(maxLength);

        public void Select() => _range.Select();

        public void AddToSelection() => _range.AddToSelection();

        public void RemoveFromSelection() => _range.RemoveFromSelection();

        public void ScrollIntoView(bool alignToTop) => _range.ScrollIntoView(alignToTop);

        public IRawElementProviderSimple[] GetChildren() => _range.GetChildren();

        private static ITextRangeProvider Theirs(ITextRangeProvider range) => range is Range ours ? ours._range : range;

        private static Range? Ours(ITextRangeProvider? range) => range is null ? null : new(range);
    }
}
