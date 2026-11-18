using Gamebook.UxFixtures;

if (args.Length != 1)
{
    throw new ArgumentException("Specify a new output directory for isolated UX fixtures.");
}

await new ProbeBookBuilder().WriteAsync(Path.GetFullPath(args[0]), CancellationToken.None);
