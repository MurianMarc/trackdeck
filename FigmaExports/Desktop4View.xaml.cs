using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TrackDeck;
using Microsoft.Data.Sqlite;

namespace FigmaExports;

public partial class Desktop4View : UserControl
{
    private readonly LocalAccount _account;
    private readonly bool _setup;

    internal Desktop4View(LocalAccount account)
    {
        _account = account;
        _setup = !account.Exists;
        InitializeComponent();
        if (_setup)
        {
            LoginHeading.Text = "Set up TrackDeck";
            LoginHint.Text = "Create a local account for this Windows profile. Use at least 10 characters for the password.";
            ConfirmPanel.Visibility = Visibility.Visible;
            SubmitCaption.Text = "CREATE ACCOUNT";
            AutomationProperties.SetName(PrototypeLink1, "Create account");
        }
    }

    internal bool TrySubmit()
    {
        string username = Username.Text.Trim();
        string password = Password.Password;
        if (username.Length == 0) return Missing(Username, "Enter your username.");
        if (password.Length == 0) return Missing(Password, "Enter your password.");

        if (_setup)
        {
            if (password.Length < 10) return Missing(Password, "Use at least 10 characters for the password.");
            if (password != Confirmation.Password) return Missing(Confirmation, "Enter the same password again.");
        }

        try
        {
            if (_setup)
            {
                _account.Create(username, password);
            }
            else if (!_account.Verify(username, password))
            {
                return Missing(Password, "The username or password is incorrect.");
            }
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or SqliteException)
        {
            LoginFeedback.Text = "TrackDeck could not access the local account. If you just created an account in another window, reopen TrackDeck.";
            return false;
        }
        finally
        {
            Password.Clear();
            Confirmation.Clear();
        }
    }

    private bool Missing(Control control, string message)
    {
        LoginFeedback.Text = message;
        control.Focus();
        return false;
    }
}
