using Flurl;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using Satori.Kimai.Tests.Globals;
using Satori.Kimai.Models;
using Shouldly;
using System.Text.Json;

namespace Satori.Kimai.Tests.TimeSheetTests;

[TestClass]
public class UpdateTimeEntryDescriptionTests
{
    public UpdateTimeEntryDescriptionTests()
    {
        var services = new KimaiServiceCollection();
        _serviceProvider = services.BuildServiceProvider();

        _connectionSettings = _serviceProvider.GetRequiredService<ConnectionSettings>();
        _mockHttp = _serviceProvider.GetRequiredService<MockHttpMessageHandler>();
    }
    #region Helpers

    #region Arrange
    private readonly ConnectionSettings _connectionSettings;

    private readonly MockHttpMessageHandler _mockHttp;
    private readonly ServiceProvider _serviceProvider;

    private Url GetUrl(int id) =>
        _connectionSettings.Url
            .AppendPathSegment("api/timesheets")
            .AppendPathSegment(id);

    #endregion Arrange

    #region Act

    private async Task UpdateTimeEntryAsync(int id, Func<HttpRequestMessage, bool> verifyRequest, params KimaiFieldUpdater[] fields)
    {
        _mockHttp.When(GetUrl(id))
            .With(verifyRequest)
            .Respond("application/json", string.Empty);

        var srv = _serviceProvider.GetRequiredService<IKimaiServer>();
        await srv.UpdateTimeEntryAsync(id, fields);
    }

    private static string ReadRequestBody(HttpRequestMessage request)
    {
        request.Content.ShouldNotBeNull();
        using var stream = request.Content.ReadAsStream();
        using var reader = new StreamReader(stream);
        var body = reader.ReadToEnd();

        if (request.Content.Headers.ContentType?.MediaType?.StartsWith("application/json") ?? false)
        {
            Console.WriteLine(PrettyJson(body));
        }
        else
        {
            Console.WriteLine(body); 
        }

        return body;
    }

    private static readonly JsonSerializerOptions WriteIndented = new() { WriteIndented = true };
    private static string PrettyJson(string body)
    {
        var doc = JsonDocument.Parse(body);
        return JsonSerializer.Serialize(doc, WriteIndented);
    }

    #endregion Act


    #endregion Helpers

    [TestMethod]
    public async Task UpdatesDescriptionAndOmitsActivityIdWhenNotProvided()
    {
        //Arrange
        const string description = "D#12345 Coding";

        //Act
        await UpdateTimeEntryAsync(1, VerifyRequest, new DescriptionUpdater(description));

        //Assert
        static bool VerifyRequest(HttpRequestMessage request)
        {
            request.Method.ShouldBe(HttpMethod.Patch);
            var body = JsonDocument.Parse(ReadRequestBody(request)).RootElement;
            body.GetProperty("description").GetString().ShouldBe("D#12345 Coding");
            body.TryGetProperty("activity", out _).ShouldBeFalse();
            body.TryGetProperty("project", out _).ShouldBeFalse();
            return true;
        }
    }

    [TestMethod]
    public async Task UpdatesProjectAndActivityAlongsideDescription()
    {
        //Arrange
        const int projectId = 123;
        const int activityId = 456;

        //Act
        await UpdateTimeEntryAsync(1, VerifyRequest, new DescriptionUpdater("Updated description"),
            new ProjectUpdater(projectId), new ActivityUpdater(activityId));

        //Assert
        static bool VerifyRequest(HttpRequestMessage request)
        {
            request.Method.ShouldBe(HttpMethod.Patch);
            var body = JsonDocument.Parse(ReadRequestBody(request)).RootElement;
            body.GetProperty("description").GetString().ShouldBe("Updated description");
            body.GetProperty("project").GetInt32().ShouldBe(123);
            body.GetProperty("activity").GetInt32().ShouldBe(456);
            body.TryGetProperty("customer", out _).ShouldBeFalse();
            return true;
        }
    }

    [TestMethod]
    public async Task UpdatesActivityIdAlongsideDescription()
    {
        //Arrange
        const string description = "D#12345 Coding";
        const int activityId = 456;

        //Act
        await UpdateTimeEntryAsync(1, VerifyRequest, new DescriptionUpdater(description), new ActivityUpdater(activityId));

        //Assert
        static bool VerifyRequest(HttpRequestMessage request)
        {
            request.Method.ShouldBe(HttpMethod.Patch);
            var body = JsonDocument.Parse(ReadRequestBody(request)).RootElement;
            body.GetProperty("description").GetString().ShouldBe("D#12345 Coding");
            body.GetProperty("activity").GetInt32().ShouldBe(456);
            return true;
        }
    }
}