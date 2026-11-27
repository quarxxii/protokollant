using Protokollant.Core.Assignment;

namespace Protokollant.Core.Tests;

public class AssignmentParserTests
{
    [Fact]
    public void Numbered_points_with_dot_and_paren()
    {
        var r = AssignmentParser.Parse("Einleitung\n1. Netzwerk planen\nPlane das Netz.\n2) Router konfigurieren\nSetze die IP.");

        Assert.Equal("Einleitung", r.Preamble);
        Assert.Collection(r.Steps,
            s => { Assert.Equal("1", s.Number); Assert.Equal("Netzwerk planen", s.Title); Assert.Equal("Plane das Netz.", s.Text); },
            s => { Assert.Equal("2", s.Number); Assert.Equal("Router konfigurieren", s.Title); Assert.Equal("Setze die IP.", s.Text); });
    }

    [Fact]
    public void Sublevels_and_lettered_subpoints()
    {
        var r = AssignmentParser.Parse("1. Planung\n1.1 Adressen\na) erste\nb) zweite\n2. Umsetzung");

        Assert.Equal(["1", "1.1", "1a", "1b", "2"], r.Steps.Select(s => s.Number));
    }

    [Fact]
    public void Prefixed_points_Aufgabe_and_Punkt()
    {
        var r = AssignmentParser.Parse("Aufgabe 1: Server installieren\ntext\nPunkt 2\nmehr");

        Assert.Equal("Server installieren", r.Steps[0].Title);
        Assert.Equal("Aufgabe 2", r.Steps[1].Title); // Titel fehlt → Ersatztitel
    }

    [Fact]
    public void Ip_address_lines_are_not_headings()
    {
        var r = AssignmentParser.Parse("1. Adressieren\n192.168.0.1 ist das Gateway\n10.0.0.0/24 ist das Netz");

        Assert.Single(r.Steps);
        Assert.Contains("192.168.0.1 ist das Gateway", r.Steps[0].Text);
    }

    [Fact]
    public void Text_without_numbering_becomes_single_step()
    {
        var r = AssignmentParser.Parse("Installiere den Webserver und teste ihn.");

        var step = Assert.Single(r.Steps);
        Assert.Equal("1", step.Number);
        Assert.Contains("Webserver", step.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n  ")]
    public void Empty_input_gives_no_steps(string? text)
    {
        Assert.Empty(AssignmentParser.Parse(text).Steps);
    }

    [Fact]
    public void Windows_line_endings_are_handled()
    {
        var r = AssignmentParser.Parse("1. Eins\r\ntext eins\r\n2. Zwei\r\ntext zwei");

        Assert.Equal(2, r.Steps.Count);
        Assert.Equal("text eins", r.Steps[0].Text);
    }
}
