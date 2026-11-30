// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.for_DirectFileSecrets.given;

namespace Cratis.Cli.for_PrivateConfigurationReplacement;

public class when_replacing_a_configuration_on_unix : given.a_config_path
{
    const UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    const UnixFileMode PrivateDirectory = PrivateFile | UnixFileMode.UserExecute;

    UnixFileMode _fileMode;
    UnixFileMode _directoryMode;

    void Establish()
    {
        if (OperatingSystem.IsWindows()) return;
        File.SetUnixFileMode(_directory, PrivateDirectory | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        File.WriteAllText(_path, Original);
        File.SetUnixFileMode(_path, PrivateFile | UnixFileMode.OtherRead);
    }

    void Because()
    {
        if (OperatingSystem.IsWindows()) return;
        Save();
        _fileMode = File.GetUnixFileMode(_path);
        _directoryMode = File.GetUnixFileMode(_directory);
    }

    [unix_only.Fact]
    void should_publish_the_replacement_with_owner_only_modes()
    {
        ReadContext().ShouldEqual(Replacement);
        _fileMode.ShouldEqual(PrivateFile);
        _directoryMode.ShouldEqual(PrivateDirectory);
        ShouldLeaveOnlyTheConfiguration();
    }
}
