using MealPlanner.Server;
using MealPlanner.Server.Features.Families.CreateFamily;

namespace MealPlanner.UnitTests.Server.Features.Families;

public sealed class CreateFamilyCommandLineTests
{
    // A refused command line never starts a host, so this needs no database.
    [Fact]
    public async Task A_command_line_that_cannot_be_read_is_refused_with_the_usage()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await CreateFamilyCommand.RunAsync(["--name", "Rivera", "--if-none"], output, error);

        Assert.Equal(ServerCommands.Refused, exitCode);
        Assert.Equal(
            ["Unknown option '--if-none'.", CreateFamilyCommand.Usage],
            error.ToString().Trim().ReplaceLineEndings("\n").Split('\n'));
        Assert.Empty(output.ToString());
    }
}
