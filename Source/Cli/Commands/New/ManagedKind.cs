// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.Commands.New;

/// <summary>
/// The kind of path the AI manifest recorded.
/// </summary>
internal enum ManagedKind
{
    /// <summary>A managed file.</summary>
    File,

    /// <summary>A managed link.</summary>
    Link,

    /// <summary>A file link that a user's own file may satisfy.</summary>
    PreservedFileLink
}
