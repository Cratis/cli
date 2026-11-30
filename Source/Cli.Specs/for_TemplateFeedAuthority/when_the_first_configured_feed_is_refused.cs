// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Xml.Linq;
using Cratis.Cli.Templates;
using Cratis.Templating;

namespace Cratis.Cli.for_TemplateFeedAuthority;

public class when_the_first_configured_feed_is_refused : given.a_feed
{
    string _root;

    void Establish()
    {
        _root = Directory.CreateTempSubdirectory("cratis-feeds-").FullName;
        var config = new XElement("configuration",
            new XElement("packageSources",
                Entry("first", new Uri(HttpOrigin, "index.json").AbsoluteUri),
                Entry("next", new Uri(HttpOrigin, "later/index.json").AbsoluteUri)),
            new XElement("packageSourceCredentials",
                new XElement("first", Entry("Username", "sample-user"), Entry("ClearTextPassword", "sample-key"))));
        config.Save(Path.Combine(_root, "nuget.config"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_stop_before_trying_the_next_feed(bool useEngine)
    {
        var store = Path.Combine(_root, "store");

        var error = await Catch.Exception(() => useEngine
            ? new TemplatingEngine(store).Acquire("Test.Pkg", "*", _root).WaitAsync(TimeSpan.FromSeconds(15))
            : new TemplatePackageSource(store, _root).GetLatestVersion("Test.Pkg").WaitAsync(TimeSpan.FromSeconds(15)));

        error.ShouldBeOfExactType<TemplateFeedRefusedError>();
        RequestCount.ShouldEqual(0);
    }

    static XElement Entry(string key, string value) => new("add", new XAttribute("key", key), new XAttribute("value", value));

    void Destroy() => Directory.Delete(_root, recursive: true);
}
