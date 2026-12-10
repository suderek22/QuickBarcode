using System;
using System.Collections;
using System.Collections.Generic;
using QRCoder;
using QRCoder.Exceptions;

internal static class QrCode
{
    internal static List<BitArray> Encode(string value)
    {
        try
        {
            using (var generator = new QRCodeGenerator())
            using (var code = generator.CreateQrCode(value, QRCodeGenerator.ECCLevel.M,
                forceUtf8: true, eciMode: QRCodeGenerator.EciMode.Utf8))
                return code.ModuleMatrix;
        }
        catch (DataTooLongException ex)
        {
            throw new QrInputTooLongException(ex);
        }
    }
}

internal sealed class QrInputTooLongException : ArgumentException
{
    internal QrInputTooLongException(Exception inner)
        : base("This text is too long for a QR code.", inner) { }
}
