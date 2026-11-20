using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services.Handlers;

public sealed class KeyComboCommandHandler(IInputSender inputSender) : ICommandHandler
{
    private static readonly Dictionary<string, ushort> VirtualKeyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CTRL"] = 0x11,
        ["CONTROL"] = 0x11,
        ["SHIFT"] = 0x10,
        ["ALT"] = 0x12,
        ["WIN"] = 0x5B,
        ["LWIN"] = 0x5B,
        ["TAB"] = 0x09,
        ["ENTER"] = 0x0D,
        ["ESC"] = 0x1B,
        ["SPACE"] = 0x20,
        ["LEFT"] = 0x25,
        ["UP"] = 0x26,
        ["RIGHT"] = 0x27,
        ["DOWN"] = 0x28,
        ["F1"] = 0x70, ["F2"] = 0x71, ["F3"] = 0x72, ["F4"] = 0x73,
        ["F5"] = 0x74, ["F6"] = 0x75, ["F7"] = 0x76, ["F8"] = 0x77,
        ["F9"] = 0x78, ["F10"] = 0x79, ["F11"] = 0x7A, ["F12"] = 0x7B
    };

    public IReadOnlyCollection<ActionType> SupportedActions { get; } = [ActionType.KeyCombo];

    public Task<CommandResult> HandleAsync(CommandRequest request, string commandId, CancellationToken cancellationToken)
    {
        if (request.Parameters is null ||
            !request.Parameters.TryGetValue("keys", out var rawKeys) ||
            string.IsNullOrWhiteSpace(rawKeys))
        {
            return Task.FromResult(CommandResult.Fail(
                commandId,
                request.Action,
                "MISSING_PARAMETER",
                "Parameter 'keys' is required (e.g., 'CTRL+SHIFT+M')."));
        }

        var tokens = rawKeys.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var virtualKeys = new List<ushort>(tokens.Length);

        foreach (var token in tokens)
        {
            if (!TryResolveVirtualKey(token, out var vk))
            {
                return Task.FromResult(CommandResult.Fail(
                    commandId,
                    request.Action,
                    "INVALID_KEY",
                    $"Unsupported key token '{token}'."));
            }

            virtualKeys.Add(vk);
        }

        inputSender.SendKeyCombo(virtualKeys);
        return Task.FromResult(CommandResult.Ok(commandId, request.Action, $"Sent key combo '{rawKeys}'."));
    }

    private static bool TryResolveVirtualKey(string token, out ushort vk)
    {
        if (VirtualKeyMap.TryGetValue(token, out vk))
        {
            return true;
        }

        if (token.Length == 1)
        {
            var ch = char.ToUpperInvariant(token[0]);
            if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                vk = ch;
                return true;
            }
        }

        vk = 0;
        return false;
    }
}
