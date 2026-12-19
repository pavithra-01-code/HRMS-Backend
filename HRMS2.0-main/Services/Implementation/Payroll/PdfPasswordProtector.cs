using iTextSharp.text.pdf;
using System.IO;

namespace Hrms.Services.Implementation.Payroll;

static class PdfPassword
{
    public static byte[] Protect(byte[] pdf, string password)
    {
        using var reader = new PdfReader(pdf);
        using var output = new MemoryStream();
        PdfEncryptor.Encrypt(reader, output, true, password, password + "-owner", PdfWriter.AllowPrinting);
        return output.ToArray();
    }
}
