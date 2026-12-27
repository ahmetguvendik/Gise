using System.Security.Cryptography;
using System.Text;

namespace Gise.Ticket.Application.Tickets;

// 80 bit rastgele, tahmin edilemez; elle girişte O → 0, I ve L → 1 kabul edilir.
public static class TicketCode
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int Length = 16;

    public static string Generate() => new(RandomNumberGenerator.GetItems<char>(Alphabet, Length));

    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var code = new StringBuilder(Length);
        foreach (var c in input.ToUpperInvariant())
        {
            if (c is '-' or ' ')
                continue;

            var mapped = c switch
            {
                'O' => '0',
                'I' or 'L' => '1',
                _ => c
            };
            if (!Alphabet.Contains(mapped) || code.Length == Length)
                return null;

            code.Append(mapped);
        }

        return code.Length == Length ? code.ToString() : null;
    }

    public static string Format(string code) => string.Join('-', code.Chunk(4).Select(part => new string(part)));
}
