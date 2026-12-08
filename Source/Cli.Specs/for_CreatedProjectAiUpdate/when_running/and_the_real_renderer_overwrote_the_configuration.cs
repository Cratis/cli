// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_real_renderer_overwrote_the_configuration : given.a_rendered_ai_configuration
{
    void Because()
    {
        Render();
        Update();
    }

    [Fact] void should_report_the_overwrite() => _creation.CreatedFiles.Single(file => file.Path == _rendered).ReplacedExisting.ShouldBeTrue();
    [Fact] void should_keep_the_overwritten_configuration() => File.Exists(_rendered).ShouldBeTrue();
}
