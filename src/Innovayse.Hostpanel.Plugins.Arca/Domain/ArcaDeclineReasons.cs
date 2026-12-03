using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Arca.Domain;

/// <summary>
/// Maps the <c>actionCode</c> the gateway reports for a declined payment to the host's gateway neutral
/// <see cref="PaymentFailureReason"/>, so the client reads a localized message and no gateway text reaches them. The codes
/// are those of the gateway's published action code table. A code the table does not list is a plain decline.
/// </summary>
internal static class ArcaDeclineReasons
{
    /// <summary>Maps an action code.</summary>
    /// <param name="actionCode">The action code of the last attempt, or <see langword="null"/> when the answer carried none.</param>
    /// <returns>The reason, or <see langword="null"/> when the answer carried no action code to read it from.</returns>
    public static PaymentFailureReason? FromActionCode(int? actionCode)
    {
        return actionCode switch
        {
            null => null,
            20 or 116 => PaymentFailureReason.InsufficientFunds,
            101 or 906 => PaymentFailureReason.ExpiredPaymentMethod,
            73 or 78 or 82 or 88 or 111 or 117 or 125 or 71015 => PaymentFailureReason.InvalidPaymentDetails,
            1 or 1434 or 4032 or -2006 or -2018 or -2020 or -2022 or -2023 or -2024 or -2025 => PaymentFailureReason.AuthenticationFailed,
            63 or 119 or 151 or 999 => PaymentFailureReason.FraudSuspected,
            100 or 110 or 121 or 123 or 814 or 902 or 903 or -20010 or -2013
                or 1112 or 1113 or 1114 or 1115 or 1116 or 1117 or 1118 => PaymentFailureReason.LimitExceeded,
            62 or 72 or 181 or 555 or 2003 or 2016 => PaymentFailureReason.PaymentMethodNotSupported,
            4 or 106 or 203 or 204 or 208 or 823 or 920 or 2030 => PaymentFailureReason.PaymentMethodBlocked,
            90 or 103 or 109 or 904 or 907 or 912 or 913 or 916 or 941 or 998 or 151018 or 151019 or -2200 => PaymentFailureReason.ProcessingError,
            _ => PaymentFailureReason.Declined,
        };
    }
}
