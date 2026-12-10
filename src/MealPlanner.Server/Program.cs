using MealPlanner.Server;
using MealPlanner.Server.Features.Families.CreateFamily;

var commands = new ServerCommands(
    serve: ServerApp.RunAsync,
    migrate: MigrateCommand.RunAsync,
    createFamily: CreateFamilyCommand.RunAsync);
return await commands.RunAsync(args, Console.Error);
