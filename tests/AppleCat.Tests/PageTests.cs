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

using System.Windows.Controls;
using AppleCat.Core;
using AppleCat.Core.Extensions;
using AppleCat.Core.Tests;

namespace AppleCat.Tests;

/// <summary>What pages, cards of links and questions about files have in them. Nothing is shown.</summary>
public sealed class PageTests
{
    [Theory]
    [InlineData("![a cat](https://cats.test/a.png) and words")]
    [InlineData("<img src=https://cats.test/a.png> and words")]
    [InlineData("[![a](https://cats.test/a.png)](https://cats.test/) and words")]
    [InlineData("[a](javascript:alert(1)) and words <javascript:alert(1)>")]
    [InlineData("[a](file:///C:/a.exe) and words <file:///C:/a.exe>")]
    [InlineData("[a]: file:///C:/a.exe\n\n[a] and words")]
    public void A_page_gets_nothing_by_itself(string markdown)
    {
        var page = PageView.Known(HelpPage.OfMarkdown(markdown));
        Assert.Contains("words", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=\"javascript", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=\"file", page, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("<p>One</p><img src=\"https://cats.test/a.png\"><p>two</p>")]
    [InlineData("<p>One</p><IMG/src=x onerror=a()><p>two</p>")]
    [InlineData("<p style=\"background:url(https://cats.test/a.png)\">One two</p>")]
    [InlineData("<p onclick=\"a()\">One two</p>")]
    [InlineData("<a href=\"file:///C:/a.exe\">One</a> two")]
    [InlineData("<a href='https://cats.test/'>One</a> two")]
    [InlineData("<p>One two</p><script>a()</script>")]
    [InlineData("<p>One two</p><iframe src=\"https://cats.test/\"")]
    [InlineData("<p>One two</p><!-- <p> -->")]
    public void Of_a_page_with_other_things_only_the_words_are_shown(string body)
    {
        var page = PageView.Known(body);
        Assert.Contains("One", page, StringComparison.Ordinal);
        Assert.Contains("two", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<", page.Replace("<p>", "", StringComparison.Ordinal).Replace("</p>", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void The_pages_of_AppleCat_are_as_they_were()
    {
        var markdown = "# One\n\nTwo **three** *four* `five` [six](https://cats.test/?a=1&b=2 \"A cat\") a < b & c\n\n- seven\n- eight\n\n3. nine\n4. ten\n\n> eleven\n\n```js\nlet a = 1 < 2;\n```\n\n---\n\nTwelve  \nthirteen";
        foreach (var body in new[] { HelpPage.OfMarkdown(markdown), HelpPage.OfMarkdown(WhatIsNew.All), ExtensionChange.PageOf([("Cats", [new("1.1.0", ["Something <new>"])])]), "<p><a href=\"#topic-keys\">Keys</a></p>" })
        {
            Assert.Same(body, PageView.Known(body));
        }
    }

    [Fact]
    public void The_help_is_as_it_was() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        var keys = HelpPage.Lists("A < b", [("Cats & \"dogs\"", [("Ctrl+<", "Goes to 'it'")])]);
        foreach (var body in new[] { HelpPage.Commands(t.App), keys })
        {
            Assert.Same(body, PageView.Known(body));
        }
    });

    [Fact]
    public void A_card_keeps_the_address_when_looking_it_up_fails()
    {
        Exception? failure = null;
        object? content = null;
        var thread = new Thread(() =>
        {
            var card = new ToolTip { Content = "https://cats.test/" };
            failure = Record.Exception(() => LinkCards.FillAsync(card, "https://cats.test/", () => throw new InvalidOperationException("broken")).GetAwaiter().GetResult())
                ?? Record.Exception(() => LinkCards.FillAsync(card, "https://cats.test/", () => Task.FromException<LinkPreview?>(new InvalidDataException())).GetAwaiter().GetResult());
            content = card.Content;
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal("https://cats.test/", content);
    }

    [Fact]
    public void Sending_a_file_in_an_encrypted_chat_says_that_the_file_is_not() => OneThread.Run(async () =>
    {
        await using var t = new TestApp();
        var (cats, ann) = (t.Network.Open("#cats", ConversationKind.Channel), t.Network.Open("ann", ConversationKind.Chat));
        Assert.Equal("Send cat.png to Net? Anyone who has the link can see it.", FileQuestion.TextFor(cats, "cat.png"));
        Assert.False(Uploads.IsEncryptedChat(ann));
        Assert.True(await Commands.TypedAsync(t.App, cats, "/setkey #cats correct-horse"));
        Assert.True(Uploads.IsEncryptedChat(cats));
        Assert.EndsWith(" The file itself isn't encrypted, and the site can see it.", FileQuestion.TextFor(cats, "cat.png"), StringComparison.Ordinal);
        Assert.False(Uploads.IsEncryptedChat(ann));
    });
}
