// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CreatedProjectAiUpdate.when_running;

public class and_the_real_renderer_created_the_configuration : given.a_rendered_ai_configuration
{
    void Establish() => Directory.Delete(Path.Combine(_app, ".cratis"), recursive: true);

    void Because()
    {
        Render();
        Update();
    }

    [Fact] void should_delete_the_new_configuration() => File.Exists(_rendered).ShouldBeFalse();
}
