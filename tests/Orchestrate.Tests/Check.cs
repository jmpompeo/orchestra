namespace Orchestrate.Tests;

// the ported checks read as `condition, message`; the message is what fails the test
static class Check
{
    public static async Task That(bool condition, string message) => await Assert.That(condition).IsTrue().Because(message);
}
