using JeffFerguson.Gepsio.Xml;
using JeffFerguson.Gepsio.Xml.Implementation.SystemXmlLinq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Schema;

namespace JeffFerguson.Gepsio.Test
{
    /// <summary>
    /// Tests for <see cref="StandardSchemaResolver"/>. None of these tests use the network.
    /// </summary>
    [TestClass]
    public class StandardSchemaResolverTests
    {
        // URL, then SHA-256 of the file as published at that URL.
        private static readonly (string Url, string Sha256)[] bundled =
        {
            ("www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd", "5DBAD94CECF42918B976449A8E1CB800D57E96442A9D0F5C00CA77E4DA831827"),
            ("www.xbrl.org/2003/xbrl-linkbase-2003-12-31.xsd", "F906CD30BC47A81BD1C97E24447F4917B21EB3D8A8B4FC520129CE2534AC5BCA"),
            ("www.xbrl.org/2003/xl-2003-12-31.xsd", "E28B0965D34F4879833B433A62D0D1E86E8B1F22E6B7642BAB861983F5BB5818"),
            ("www.xbrl.org/2003/xlink-2003-12-31.xsd", "5FFA8CB747CCD11E0D6420CF5668B60E3B7A64E20915D0E1774E5559D3343971"),
            ("www.xbrl.org/2005/xbrldt-2005.xsd", "CAF850F08D74C087C7946E6EA6D9FB5C0E9F8EDF63BF639CCB9143E77E3390C7"),
            ("www.xbrl.org/2006/ref-2006-02-27.xsd", "FAE0144A41EDF741C3B74C866988F64D24714DBA4CA822258DEA8B490B7904B7"),
            ("www.xbrl.org/2008/generic-label.xsd", "A3E306DFCA68EF67E92BDEA049B7D68F7CD43C63E7B6B1E0ED4E3C2216E9BACA"),
            ("www.xbrl.org/2008/generic-link.xsd", "FE0D65342B89B760BB62B3CBEA6A8C11F8E7381970E187A2D88984EA3320893D"),
            ("www.xbrl.org/2008/variable.xsd", "F6E20B7504DE6EBF488EE4069CFBC830A0EBE40454B8E632D296A463C733E45E"),
            ("www.xbrl.org/2010/generic-message.xsd", "EFF63C3833FA75DB1E4FB722611FF8C6EFF0FFCA3D84D0E33248730A1C11EEB4"),
            ("www.xbrl.org/2010/validation-message.xsd", "16895D54D058C4746140530F2B8C15E237F8DBB3AA20B71AF982AA431968B160"),
            ("www.xbrl.org/dtr/type/numeric-2009-12-16.xsd", "5D5A951356396CA5CDEDAE38DEF3A7C243AC49394B77670E6B76E00A3A9B966E"),
            ("www.xbrl.org/dtr/type/nonNumeric-2009-12-16.xsd", "8D932E134A34B692D917919B1BF38C3106CF54B3F085F02850A51EB8DB8F347B"),
            ("xbrl.org/dtr/type/numeric-2009-12-16.xsd", "5D5A951356396CA5CDEDAE38DEF3A7C243AC49394B77670E6B76E00A3A9B966E"),
            ("xbrl.org/dtr/type/nonNumeric-2009-12-16.xsd", "8D932E134A34B692D917919B1BF38C3106CF54B3F085F02850A51EB8DB8F347B"),
            ("www.xbrl.org/lrr/role/negated-2009-12-16.xsd", "B6B3FDD3BB93DAD157F13586B5B9F14998B4940875C78AF3F29D28116CC0092A"),
        };

        private static string Sha256Of(Stream stream)
        {
            using (stream)
            using (var sha = SHA256.Create())
            {
                return Convert.ToHexString(sha.ComputeHash(stream));
            }
        }

        [TestMethod]
        public void EveryBundledUrlMapsToBytesIdenticalToThePublishedFile()
        {
            foreach (var (url, expectedHash) in bundled)
            {
                foreach (var scheme in new[] { "http", "https" })
                {
                    var stream = StandardSchemaResolver.OpenBundled(new Uri($"{scheme}://{url}"));
                    Assert.IsNotNull(stream, $"{scheme}://{url} was not mapped.");
                    Assert.AreEqual(expectedHash, Sha256Of(stream), $"{scheme}://{url}");
                }
            }
        }

        [TestMethod]
        public void HostCaseDoesNotMatter()
        {
            var stream = StandardSchemaResolver.OpenBundled(new Uri("HTTP://WWW.XBRL.ORG/2003/xbrl-instance-2003-12-31.xsd"));
            Assert.IsNotNull(stream);
            stream.Dispose();
        }

        [TestMethod]
        public void UnknownAndLookAlikeUrlsAreNotMapped()
        {
            var notMapped = new[]
            {
                "http://www.xbrl.org/2003/xbrl-instance-2003-07-22.xsd",
                "http://www.xbrl.org/2003/xbrl-linkbase-2003-21-31.xsd",
                "http://www.xbrl.org/2003/XBRL-INSTANCE-2003-12-31.xsd",
                "http://www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd?v=2",
                "http://www.xbrl.org:8080/2003/xbrl-instance-2003-12-31.xsd",
                "http://www.xbrl.org.example.com/2003/xbrl-instance-2003-12-31.xsd",
                "http://example.com/www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd",
                "http://example.com/2003/xbrl-instance-2003-12-31.xsd",
                "http://xbrl.org/2003/xbrl-instance-2003-12-31.xsd",
                "http://www.xbrl.org/2003/",
                "ftp://www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd",
                "file:///C:/www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd",
            };
            foreach (var url in notMapped)
            {
                Assert.IsFalse(StandardSchemaResolver.TryGetBundledResourceName(new Uri(url), out _), url);
            }
        }

        [TestMethod]
        public void GetEntityReturnsTheBundledStreamWithoutTouchingTheNetwork()
        {
            var handler = new StubHandler(request => throw new AssertFailedException("The network must not be used."));
            var resolver = new StandardSchemaResolver(new HttpClient(handler));
            var uri = new Uri("http://www.xbrl.org/2005/xbrldt-2005.xsd");
            var stream = (Stream)resolver.GetEntity(uri, null, typeof(Stream));
            Assert.AreEqual("CAF850F08D74C087C7946E6EA6D9FB5C0E9F8EDF63BF639CCB9143E77E3390C7", Sha256Of(stream));
            Assert.AreEqual(0, handler.RequestCount);
        }

        [TestMethod]
        public void UnbundledUrlIsFetchedWithADescriptiveUserAgent()
        {
            var handler = new StubHandler(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<x/>", Encoding.UTF8) });
            var resolver = new StandardSchemaResolver(new HttpClient(handler));
            using (var stream = (Stream)resolver.GetEntity(new Uri("http://example.com/a.xsd"), null, typeof(Stream)))
            using (var reader = new StreamReader(stream))
            {
                Assert.AreEqual("<x/>", reader.ReadToEnd());
            }
            Assert.AreEqual(1, handler.RequestCount);
            StringAssert.StartsWith(handler.LastUserAgent, "Gepsio/");
            StringAssert.Contains(handler.LastUserAgent, "github.com/JeffFerguson/gepsio");
            Assert.AreEqual(0, resolver.FetchFailures.Count);
        }

        [TestMethod]
        public void Http429NamesTheUrlAndStatusAndIsNotRetried()
        {
            var handler = new StubHandler(request => new HttpResponseMessage((HttpStatusCode)429) { ReasonPhrase = "Too Many Requests" });
            var resolver = new StandardSchemaResolver(new HttpClient(handler));
            var uri = new Uri("http://example.com/throttled.xsd");
            var ex = Assert.ThrowsException<HttpRequestException>(() => resolver.GetEntity(uri, null, typeof(Stream)));
            StringAssert.Contains(ex.Message, "http://example.com/throttled.xsd");
            StringAssert.Contains(ex.Message, "429");
            Assert.AreEqual((HttpStatusCode)429, ex.StatusCode);
            Assert.AreEqual(1, handler.RequestCount);
            Assert.AreEqual(1, resolver.FetchFailures.Count);
        }

        [TestMethod]
        public void CompileFailureNamesTheFailedFetchInsteadOfOnlyTheMissingType()
        {
            var handler = new StubHandler(request => new HttpResponseMessage((HttpStatusCode)429));
            var schemaSet = new SchemaSet(new StandardSchemaResolver(new HttpClient(handler)));
            // The first import is bundled and must resolve locally. The second is not bundled and is throttled.
            var schemaText = @"<xs:schema xmlns:xs=""http://www.w3.org/2001/XMLSchema"" targetNamespace=""http://example.com/t"" xmlns:t=""http://example.com/t"" xmlns:other=""http://example.com/other"" xmlns:xbrli=""http://www.xbrl.org/2003/instance"" elementFormDefault=""qualified"">
  <xs:import namespace=""http://www.xbrl.org/2003/instance"" schemaLocation=""http://www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd""/>
  <xs:import namespace=""http://example.com/other"" schemaLocation=""http://example.com/other.xsd""/>
  <xs:element name=""a"" type=""other:missingType""/>
</xs:schema>";
            var schema = new Schema();
            Assert.IsTrue(schema.Read(new MemoryStream(Encoding.UTF8.GetBytes(schemaText)), "http://example.com/t.xsd"));
            var ex = Assert.ThrowsException<XmlSchemaException>(() =>
            {
                schemaSet.Add(schema);
                schemaSet.Compile();
            });
            StringAssert.Contains(ex.Message, "http://example.com/other.xsd");
            StringAssert.Contains(ex.Message, "429");
            Assert.IsNotNull(ex.InnerException);
            Assert.AreEqual(1, handler.RequestCount, "Only the unbundled import may be requested.");
        }

        [TestMethod]
        public void BundledImportsCompileWithoutAnyRequest()
        {
            var handler = new StubHandler(request => throw new AssertFailedException("The network must not be used."));
            var schemaSet = new SchemaSet(new StandardSchemaResolver(new HttpClient(handler)));
            var schemaText = @"<xs:schema xmlns:xs=""http://www.w3.org/2001/XMLSchema"" targetNamespace=""http://example.com/t"" xmlns:xbrli=""http://www.xbrl.org/2003/instance"" elementFormDefault=""qualified"">
  <xs:import namespace=""http://www.xbrl.org/2003/instance"" schemaLocation=""https://WWW.xbrl.org/2003/xbrl-instance-2003-12-31.xsd""/>
  <xs:element name=""amount"" type=""xbrli:monetaryItemType"" substitutionGroup=""xbrli:item"" xbrli:periodType=""instant""/>
</xs:schema>";
            var schema = new Schema();
            Assert.IsTrue(schema.Read(new MemoryStream(Encoding.UTF8.GetBytes(schemaText)), "http://example.com/t.xsd"));
            schemaSet.Add(schema);
            schemaSet.Compile();
            Assert.AreEqual(0, handler.RequestCount);
        }

        [TestMethod]
        public void OpenHttpUrlServesBundledSchemaWithoutARequestAndIgnoresOtherPaths()
        {
            var handler = new StubHandler(request => throw new AssertFailedException("The network must not be used."));
            var client = new HttpClient(handler);
            Assert.AreEqual("5DBAD94CECF42918B976449A8E1CB800D57E96442A9D0F5C00CA77E4DA831827",
                Sha256Of(StandardSchemaResolver.OpenHttpUrl("http://www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd", client)));
            Assert.IsNull(StandardSchemaResolver.OpenHttpUrl(@"C:\data\schema.xsd", client));
            Assert.IsNull(StandardSchemaResolver.OpenHttpUrl("relative/schema.xsd", client));
            Assert.IsNull(StandardSchemaResolver.OpenHttpUrl("file:///C:/data/schema.xsd", client));
            Assert.AreEqual(0, handler.RequestCount);
        }

        [TestMethod]
        public void OpenHttpUrlFetchesOtherUrlsOnceAndFailsLoudly()
        {
            var ok = new StubHandler(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<x/>") });
            using (var stream = StandardSchemaResolver.OpenHttpUrl("https://example.com/a.xsd", new HttpClient(ok)))
            {
                Assert.IsNotNull(stream);
            }
            Assert.AreEqual(1, ok.RequestCount);
            StringAssert.StartsWith(ok.LastUserAgent, "Gepsio/");

            var throttled = new StubHandler(request => new HttpResponseMessage((HttpStatusCode)429));
            var ex = Assert.ThrowsException<HttpRequestException>(() => StandardSchemaResolver.OpenHttpUrl("http://example.com/b.xsd", new HttpClient(throttled)));
            StringAssert.Contains(ex.Message, "http://example.com/b.xsd");
            StringAssert.Contains(ex.Message, "429");
            Assert.AreEqual(1, throttled.RequestCount);
        }

        [TestMethod]
        public void SchemaReadAndDocumentLoadOfAStandardSchemaUrlUseTheBundledCopy()
        {
            const string url = "http://www.xbrl.org/2003/xbrl-instance-2003-12-31.xsd";
            var schema = new Schema();
            Assert.IsTrue(schema.Read(url));

            var document = new Document();
            document.Load(url); // must not throw; the bundled copy needs no network
        }

        [TestMethod]
        public async Task OpenHttpUrlAsyncServesBundledSchemaWithoutARequest()
        {
            var handler = new StubHandler(request => throw new AssertFailedException("The network must not be used."));
            var stream = await StandardSchemaResolver.OpenHttpUrlAsync("https://WWW.xbrl.org/2005/xbrldt-2005.xsd", new HttpClient(handler));
            Assert.AreEqual("CAF850F08D74C087C7946E6EA6D9FB5C0E9F8EDF63BF639CCB9143E77E3390C7", Sha256Of(stream));
            Assert.IsNull(await StandardSchemaResolver.OpenHttpUrlAsync(@"C:\data\schema.xsd", new HttpClient(handler)));
            Assert.AreEqual(0, handler.RequestCount);
        }

        [TestMethod]
        public async Task OpenHttpUrlAsyncFetchesOnceWithUserAgentAndFailsLoudlyOn429()
        {
            var ok = new StubHandler(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<x/>") });
            using (var stream = await StandardSchemaResolver.OpenHttpUrlAsync("http://example.com/a.xml", new HttpClient(ok)))
            using (var reader = new StreamReader(stream))
            {
                Assert.AreEqual("<x/>", reader.ReadToEnd());
            }
            Assert.AreEqual(1, ok.RequestCount);
            StringAssert.StartsWith(ok.LastUserAgent, "Gepsio/");

            var throttled = new StubHandler(request => new HttpResponseMessage((HttpStatusCode)429));
            var ex = await Assert.ThrowsExceptionAsync<HttpRequestException>(() => StandardSchemaResolver.OpenHttpUrlAsync("http://example.com/b.xml", new HttpClient(throttled)));
            StringAssert.Contains(ex.Message, "http://example.com/b.xml");
            StringAssert.Contains(ex.Message, "429");
            Assert.AreEqual((HttpStatusCode)429, ex.StatusCode);
            Assert.AreEqual(1, throttled.RequestCount);
        }

        [TestMethod]
        public async Task DocumentLoadAsyncOfAStandardSchemaUrlUsesTheBundledCopy()
        {
            var document = new Document();
            await document.LoadAsync("http://www.xbrl.org/2003/xlink-2003-12-31.xsd"); // must not throw offline
        }

        private class StubHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> thisResponder;

            public int RequestCount { get; private set; }

            public string LastUserAgent { get; private set; }

            public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            {
                thisResponder = responder;
            }

            private HttpResponseMessage Respond(HttpRequestMessage request)
            {
                RequestCount++;
                LastUserAgent = request.Headers.UserAgent.ToString();
                return thisResponder(request);
            }

            protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) => Respond(request);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(Respond(request));
        }
    }
}
