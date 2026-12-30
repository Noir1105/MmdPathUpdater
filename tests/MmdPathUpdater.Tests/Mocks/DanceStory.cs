namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// The story used throughout the tests: a project "dance" was made while everything
    /// lived on one drive. Since then the user moved the Effects and Music folders into
    /// E:\MMD (same inner layout), moved the models into E:\MMD\Characters (different
    /// folder name), and left the stage where it was. Everything is on an in-memory
    /// disk; no real drive is involved.
    ///
    /// 8 files are used, 7 of them missing. Locating ikClut.x teaches a rule that fixes
    /// five more; miku.pmx needs a pick of its own because its folder was renamed.
    /// </summary>
    internal static class DanceStory
    {
        public const string Pmm = @"C:\MMD\Projects\dance.pmm";
        public const string Emm = @"C:\MMD\Projects\dance.emm";

        public static FakeFileOps Disk()
        {
            var pmm = new PmmBuilder { SoundPath = @"D:\Music\song.wav", SoundOn = true };
            pmm.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = @"D:\Models\Miku\miku.pmx" });
            pmm.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = @"D:\Stages\Stage\stage.pmx" });
            pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "ikClut.x", Path = @"D:\Effects\ikClut\ikClut.x" });
            pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "Diffusion.x", Path = @"D:\Effects\Diffusion7\Diffusion.x" });

            EmmBuilder emm = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object")
                    .Line("Acs1", @"D:\Effects\ikClut\ikClut.x")
                    .Line("Acs2", @"D:\Effects\Diffusion7\Diffusion.x")
                    .Line("Pmd3", @"D:\Models\Miku\miku.pmx")
                    .Line("Pmd4", @"D:\Stages\Stage\stage.pmx")
                .Section("Effect")
                    .Line("Default", "none")
                    .Line("Pmd3", @"D:\Effects\Shader\full.fx")
                    .Line("Pmd3.show", "true")
                    .Line("Pmd3[0]", @"D:\Effects\Shader\skin.fx")
                .Section("Effect@LightMap")
                    .Line("Owner", "Acs1")
                    .Line("Pmd3", @"D:\Effects\Shader\full.fx")
                    .Line("Pmd4", @"D:\Effects\SvSSAO\SvSSAO.fx");

            return new FakeFileOps()
                .AddFile(Pmm, pmm.Build())
                .AddFile(Emm, emm.Build())
                .AddFiles(
                    @"D:\Stages\Stage\stage.pmx",                 // not moved
                    @"E:\MMD\Effects\ikClut\ikClut.x",
                    @"E:\MMD\Effects\Diffusion7\Diffusion.x",
                    @"E:\MMD\Effects\Shader\full.fx",
                    @"E:\MMD\Effects\Shader\skin.fx",
                    @"E:\MMD\Effects\SvSSAO\SvSSAO.fx",
                    @"E:\MMD\Music\song.wav",
                    @"E:\MMD\Characters\Miku\miku.pmx");          // moved AND its folder renamed
        }
    }
}
