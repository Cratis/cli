// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Environments.for_ProjectEnvironments;

public class when_saving_over_a_changed_file : a_temp_project
{
    const string Name = "production";
    const string ExternalChange = "# changed by another process\n";
    EnvironmentDocument _document;
    string _revision;
    Exception _error;

    void Establish()
    {
        _environments.Save(Name, new EnvironmentDocument());
        (_document, _revision) = _environments.Read(Name)!.Value;
        File.WriteAllText(_environments.PathFor(Name), ExternalChange);
    }

    void Because() => _error = Catch.Exception(() => _environments.Save(Name, _document, _revision));

    [Fact] void should_report_a_conflict() => _error.ShouldBeOfExactType<EnvironmentException>();
    [Fact] void should_keep_the_external_change() => FileText(Name).ShouldEqual(ExternalChange);
    [Fact] void should_not_leave_a_temporary_file() => Directory.EnumerateFiles(_environments.EnvironmentsDirectory, "*.tmp").ShouldBeEmpty();
    [Fact] void should_refuse_to_create_over_an_existing_file() => Catch.Exception(() => _environments.Save(Name, _document, expectedRevision: null)).ShouldBeOfExactType<EnvironmentException>();
}
