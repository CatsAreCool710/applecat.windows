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

using System.Windows;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>Makes an account on a network, with the server itself or with NickServ, and has AppleCat log in to it.</summary>
internal static class RegisterAccount
{
    internal static Field Email(bool isByServer) => new(isByServer ? "_Email (some networks need one)" : "_Email (most networks need one)") { Purpose = InputScopeNameValue.EmailSmtpAddress };

    internal static Field Account(string nick) => new("_Account name", nick) { WhyNot = Field.Word, Purpose = InputScopeNameValue.LogOnName };

    public static async Task AskAsync(Window owner, ChatNetwork network)
    {
        var isByServer = network.MakesAccounts;
        var email = Email(isByServer);
        var password = new Field("_Password", Kind: FieldKind.Password) { WhyNot = ChatNetwork.WhyNotPassword };
        var title = $"Register an account on {network.Title}";
        if (!isByServer)
        {
            if (FieldsWindow.For(owner, title, $"NickServ registers an account for your nick, {network.Nick}. AppleCat logs in to it from then on.", email, password) is [var to, var secret])
            {
                network.App.Announcer.Answer((await network.RegisterAsync(network.Nick, to, secret)).Text);
            }

            return;
        }

        if (FieldsWindow.For(owner, title, "AppleCat logs in to the account from then on.", Account(network.Nick), email, password)
            is not [var account, var address, var chosen])
        {
            return;
        }

        network.App.Announcer.Answer("Registering");
        var answer = await network.RegisterAsync(account, address, chosen);
        while (answer.NeedsCode)
        {
            if (FieldsWindow.For(owner, "Verify your account", answer.Text, new Field("_Code you were sent") { WhyNot = Field.Word }) is not [var code])
            {
                return;
            }

            // A wrong code can be typed again.
            answer = await network.FinishAccountAsync(code);
        }

        MessageBox.Show(owner, answer.IsDone ? $"The account {account} is yours. AppleCat logs in to it from now on." : answer.Text.TrimEnd('.') + ".",
            title, MessageBoxButton.OK, answer.IsDone ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }
}
