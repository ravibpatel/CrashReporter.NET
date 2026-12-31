using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;
using CrashReporterDotNET;
using CrashReporterDotNET.DrDump;
using CrashReporterDotNET.com.drdump;

namespace CrashReporterTest
{
    // Offline smoke tests. No submissions are made to Doctor Dump or SMTP.
    internal static class SmokeTests
    {
        internal static void Run()
        {
            var report = new ReportCrash("test@example.invalid")
            {
                AnalyzeWithDoctorDump = false,
                ApplicationTitle = "CrashReporterTest",
                ApplicationVersion = "1.0",
                Exception = new InvalidOperationException("Test <message>")
            };

            using (var dialog = new CrashReport(report))
            using (var progress = new ProgressDialog())
            using (var form = new FormMain())
            {
                Assert(dialog.Text.Contains("CrashReporterTest"), "Crash report dialog failed to load.");
                Assert(report.CreateHtmlReport("comment").Contains("Test &lt;message&gt;"), "HTML encoding failed.");
            }

            var tempFile = Path.GetTempFileName();
            try
            {
                byte[] image = { 1, 2, 3, 4 };
                File.WriteAllText(tempFile, JsonSerializer.Serialize(new { ExceptionMessage = "saved", ScreenShot = image }));
                var loaded = ReportCrash.SelectFailedReport(new FileInfo(tempFile));
                Assert(loaded.Exception?.Message == "saved" && loaded.ScreenShot.SequenceEqual(image), "Base64 retry report failed.");
                File.WriteAllText(tempFile, "{\"ExceptionMessage\":\"saved\",\"ScreenShot\":null}");
                loaded = ReportCrash.SelectFailedReport(new FileInfo(tempFile));
                Assert(loaded.Exception?.Message == "saved" && loaded.ScreenShot == null, "Retry without screenshot failed.");
                File.WriteAllText(tempFile, "{\"ExceptionMessage\":\"saved\",\"ScreenShot\":[1,2,3,4]}");
                loaded = ReportCrash.SelectFailedReport(new FileInfo(tempFile));
                Assert(loaded.ScreenShot.SequenceEqual(image), "Legacy JSON array failed.");
            }
            finally
            {
                File.Delete(tempFile);
            }

            var app = DrDumpService.ApplicationElement(new Application { AppName = "test" });
            Assert(app.Elements().Select(e => e.Name.LocalName).SequenceEqual(
                new[] { "AppName", "ApplicationGUID", "CompanyName", "Email", "MainModule", "V1", "V2", "V3", "V4" }),
                "SOAP application members do not match the XSD.");
            var exception = DrDumpService.ExceptionInfoElement("Exception", new ExceptionInfo
            {
                InnerException = new ExceptionInfo { Type = "InnerException" }
            });
            Assert(exception.Elements().Select(e => e.Name.LocalName).SequenceEqual(
                new[] { "HResult", "InnerException", "Message", "Source", "StackTrace", "Type" }),
                "SOAP exception members do not match the XSD.");
            XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
            Assert((string)app.Elements().Single(e => e.Name.LocalName == "ApplicationGUID").Attribute(xsi + "nil") == "true",
                "Optional GUID must use xsi:nil.");

            Console.WriteLine("CrashReporter.NET smoke tests passed.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
