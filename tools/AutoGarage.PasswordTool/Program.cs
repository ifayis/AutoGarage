using System.Text;
using BC = BCrypt.Net.BCrypt;

Console.Write("Enter the new admin password: ");

var password = ReadPassword();

if (password.Length < 12)
{
    Console.WriteLine("\nUse a password with at least 12 characters.");
    return;
}

var hash = BC.HashPassword(password, workFactor: 12);

Console.WriteLine("\n\nGenerated BCrypt hash:");
Console.WriteLine(hash);

Console.WriteLine(
    "\nCopy the hash into your SSMS INSERT statement. Do not share your password or hash publicly.");

static string ReadPassword()
{
    var password = new StringBuilder();

    while (true)
    {
        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)
            break;

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
                password.Length--;

            continue;
        }

        if (!char.IsControl(key.KeyChar))
            password.Append(key.KeyChar);
    }

    return password.ToString();
}