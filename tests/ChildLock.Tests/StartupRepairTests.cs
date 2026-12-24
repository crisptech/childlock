namespace ChildLock.Tests;

public class StartupRepairTests
{
    const string Exe = @"C:\Tools\ChildLock.exe";
    const string OldExe = @"C:\Old\ChildLock.exe";
    static readonly StartupRepair Nothing = new(false, false, false, false);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Does_nothing_when_sign_in_is_off_or_already_right(bool elevated)
    {
        Assert.Equal(Nothing, StartupRepair.Plan(null, null, null, Exe, elevated));
        Assert.Equal(Nothing, StartupRepair.Plan(Exe.ToUpperInvariant(), null, null, Exe, elevated));
    }

    [Theory]
    [InlineData(Exe)]
    [InlineData(OldExe)]
    public void Moves_an_old_task_to_the_new_name_when_elevated(string legacyTarget)
    {
        Assert.Equal(new StartupRepair(WriteTask: true, DeleteLegacyTask: true, false, false),
            StartupRepair.Plan(null, legacyTarget, null, Exe, elevated: true));
    }

    [Fact]
    public void Leaves_an_old_task_working_without_admin_rights()
    {
        Assert.Equal(Nothing, StartupRepair.Plan(null, OldExe, null, Exe, elevated: false));
    }

    [Fact]
    public void Only_removes_the_old_task_when_the_new_one_is_already_right()
    {
        Assert.Equal(new StartupRepair(false, DeleteLegacyTask: true, false, false),
            StartupRepair.Plan(Exe, OldExe, null, Exe, elevated: true));
    }

    [Fact]
    public void Repoints_a_task_after_the_exe_moved()
    {
        Assert.Equal(new StartupRepair(WriteTask: true, false, false, false), StartupRepair.Plan(OldExe, null, null, Exe, elevated: true));
        Assert.Equal(Nothing, StartupRepair.Plan(OldExe, null, null, Exe, elevated: false));
    }

    [Fact]
    public void Turns_a_run_entry_into_a_task_when_elevated_and_repoints_it_otherwise()
    {
        Assert.Equal(new StartupRepair(WriteTask: true, false, DeleteRunEntry: true, false),
            StartupRepair.Plan(null, null, Exe, Exe, elevated: true));
        Assert.Equal(Nothing, StartupRepair.Plan(null, null, Exe, Exe, elevated: false));
        Assert.Equal(new StartupRepair(false, false, false, WriteRunEntry: true),
            StartupRepair.Plan(null, null, OldExe, Exe, elevated: false));
    }

    [Fact]
    public void Task_names_differ_so_an_old_task_can_be_told_apart()
    {
        Assert.Equal(@"CrispTech\ChildLock", StartupTaskXml.TaskName);
        Assert.Equal(@"PureTech\ChildLock", StartupTaskXml.LegacyTaskName);
    }
}
