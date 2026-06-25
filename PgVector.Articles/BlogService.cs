using HtmlAgilityPack;

namespace PgVector.Articles;

public class BlogService(HttpClient httpClient)
{
    public async Task<(string Title, string Content)> GetTitleAndContentAsync(string url)
    {
        var response = await httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var htmlContent = await response.Content.ReadAsStringAsync();

        return ExtractArticle(htmlContent);
    }

    private static (string Title, string Content) ExtractArticle(string htmlContent)
    {
        var htmlDoc = new HtmlDocument();
        htmlDoc.LoadHtml(htmlContent);

        var articleNode = htmlDoc.DocumentNode.SelectSingleNode("//article");
        var title = htmlDoc.DocumentNode.SelectSingleNode("//title");

        // Remove sponsorship content div if it exists
        var sponsorshipDiv = articleNode
            .SelectSingleNode(".//div[contains(@class, 'sponsorship-content')]");

        if (sponsorshipDiv is not null)
        {
            sponsorshipDiv.Remove();
        }

        // Remove div containing "Sponsor" in class or text if it exists
        var sponsorDiv = articleNode
            .SelectSingleNode(".//div[contains(@class, 'Sponsor') or contains(text(), 'Sponsor')]");

        if (sponsorDiv is not null)
        {
            sponsorDiv.Remove();
        }

        return (title.InnerText.Trim(), articleNode.InnerText.Trim());
    }
}
