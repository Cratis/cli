// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Cratis.Cli.for_LocalPathRedaction;

public class when_applying_to_text : Specification
{
    [Theory]
    [InlineData("LINUX", "file://localhost/home/ann/shop/A.cs", "file://localhost./A.cs")]
    [InlineData("LINUX", "file:///home/ann/config", "file://~/config")]
    [InlineData("LINUX", "csc -I/home/ann/shop/include --lib/home/ann/lib", "csc -I./include --lib~/lib")]
    [InlineData("LINUX", "/home/ann/shop", ".")]
    [InlineData("LINUX", "/Home/Ann/config", "/Home/Ann/config")]
    [InlineData("LINUX", "/home/anna/x /backup/home/ann/x my-lib/home/ann/x", "/home/anna/x /backup/home/ann/x my-lib/home/ann/x")]
    [InlineData("OSX", "/Home/Ann/Shop/A.cs", "./A.cs")]
    [InlineData("OSX", "/private/home/ann/shop/A.cs file:///private/home/ann/b", "./A.cs file://~/b")]
    public void should_replace_only_the_target_and_home_folders(string platform, string text, string expected) =>
        new LocalPathRedaction("/home/ann/shop", "/home/ann", OSPlatform.Create(platform)).Apply(text).ShouldEqual(expected);

    [Theory]
    [InlineData(@"C:\Users\Ann\Shop\A.cs", @".\A.cs")]
    [InlineData("C:/Users/Ann/Shop/A.cs", "./A.cs")]
    [InlineData("c:/users/ann/config", "~/config")]
    [InlineData(@"""C:\\Users\\Ann\\Shop\\A.cs""", @""".\\A.cs""")]
    [InlineData("file:///C:/Users/Ann/Shop/A.cs", "file:///./A.cs")]
    [InlineData("-IC:/Users/Ann/include", "-I~/include")]
    [InlineData("C:/Users/Anna/config", "C:/Users/Anna/config")]
    public void should_accept_both_separators_on_windows(string text, string expected) =>
        new LocalPathRedaction(@"C:\Users\Ann\Shop\", @"C:\Users\Ann", OSPlatform.Windows).Apply(text).ShouldEqual(expected);

    [Fact]
    public void should_replace_a_folder_that_was_resolved_to_its_private_alias() =>
        new LocalPathRedaction("/private/var/shop", "/Users/ann", OSPlatform.OSX).Apply("/var/shop/A.cs /private/var/shop/B.cs").ShouldEqual("./A.cs ./B.cs");

    [Fact]
    public void should_replace_an_escaped_folder_in_a_uri() =>
        new LocalPathRedaction("/home/ann/my shop", "/home/ann", OSPlatform.Linux).Apply("file:///home/ann/my%20shop/A.cs").ShouldEqual("file://./A.cs");

    [Fact]
    public void should_leave_routes_alone_when_the_target_is_directly_beneath_the_root() =>
        new LocalPathRedaction("/app", "/home/ann", OSPlatform.Linux).Apply("GET /app/orders").ShouldEqual("GET /app/orders");

    [Fact]
    public void should_leave_other_folders_alone_when_the_target_is_a_drive_root() =>
        new LocalPathRedaction(@"C:\", @"C:\Users\Ann", OSPlatform.Windows).Apply(@"C:\Tools\csc.exe").ShouldEqual(@"C:\Tools\csc.exe");
}
