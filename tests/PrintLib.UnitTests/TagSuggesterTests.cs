using FluentAssertions;
using PrintLib.Application.Library;

namespace PrintLib.UnitTests;

public sealed class TagSuggesterTests
{
    [Fact]
    public void Folder_names_and_words_of_file_names_become_suggestions()
    {
        var tags = TagSuggester.Suggest(["Figuren/Drachen/DrachenKopf_v2.stl", "Figuren/Drachen/drachen-schwanz.stl"], []);

        tags.Should().Contain(["Figuren", "Drachen"]);
        tags.Should().NotContain(["stl", "v2", "2"]);
        tags.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Known_tags_keep_their_spelling_and_come_first()
    {
        var tags = TagSuggester.Suggest(["Kisten/halter_wand.stl"], ["WAND"]);

        tags[0].Should().Be("WAND");
    }

    [Fact]
    public void Tags_the_files_already_have_and_filler_words_are_left_out()
    {
        var tags = TagSuggester.Suggest(["Halter/final_copy_Halter.stl"], [], ["halter"]);

        tags.Should().BeEmpty();
    }

    [Fact]
    public void Camel_case_is_split_and_the_list_is_limited()
    {
        TagSuggester.Suggest(["WandHalterSchrauben.stl"], []).Should().BeEquivalentTo(["Wand", "Halter", "Schrauben"]);
        TagSuggester.Suggest([string.Join('/', Enumerable.Range(0, 30).Select(i => $"ordner{(char)('a' + i % 26)}{i}")) + "/x.stl"], [])
            .Count.Should().BeLessThanOrEqualTo(8);
    }
}
