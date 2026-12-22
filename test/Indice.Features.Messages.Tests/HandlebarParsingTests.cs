using System.Dynamic;
using System.Globalization;
using System.Text.Json;
using HandlebarsDotNet;
using Indice.Features.Messages.Core.Rendering;
using Indice.Serialization;
using Xunit;

namespace Indice.Features.Messages.Tests;
public class HandlebarParsingTests
{
    [InlineData("{\"Description\": \"IsSuccess value is false, output should be FALSE\",\"IsSuccess\": false}", "{{#if data.IsSuccess }}TRUE{{else}}FALSE{{/if}}", "FALSE")]
    [InlineData("{\"Description\": \"IsSuccess value is true, output should be TRUE\",\"IsSuccess\": true}", "{{#if data.IsSuccess }}TRUE{{else}}FALSE{{/if}}", "TRUE")]
    [InlineData("{\"Description\": \"IsSuccess value is missing, output should be FALSE\",\"NotSuccess\": true}", "{{#if data.IsSuccess }}TRUE{{else}}FALSE{{/if}}", "FALSE")]
    [InlineData("{\"Description\": \"IsSuccess value is not bool, output should be TRUE\",\"IsSuccess\": \"otinanane\"}", "{{#if data.IsSuccess }}TRUE{{else}}FALSE{{/if}}", "TRUE")]
    [InlineData("{\"Innner\":{\"Description\": \"IsSuccess value is false, output should be FALSE\",\"IsSuccess\": false}}", "{{#if data.Innner.IsSuccess }}TRUE{{else}}FALSE{{/if}}", "FALSE")]
    [InlineData("{\"Innner\":{\"Description\": \"IsSuccess value is true, output should be TRUE\",\"IsSuccess\": true}}", "{{#if data.Innner.IsSuccess }}TRUE{{else}}FALSE{{/if}}", "TRUE")]
    [InlineData(
        "{\"customData\":{\"mitosStatus\":{\"Abandoned\":true}}}",
        "{{#if data.customData.mitosStatus.Abandoned}}Abandoned{{/if}}{{#if data.customData.mitosStatus.Approved}}Approved{{/if}}{{#if data.customData.mitosStatus.Disbursement}}Disbursement{{/if}}",
        "Abandoned")]
    [InlineData(@"{""items"": [
      {""title"": ""1"", ""href"": ""https://one.com""},
      {""title"": ""2"",""href"": ""https://two.com""}
    ]}", "This should repeat:\n{{#each data.items}}- {{title}}: {{href}} \n{{/each}}", "This should repeat:\n- 1: https://one.com \n- 2: https://two.com \n")]
    [Theory]
    public void ParseInputDataToHandlebar(string data, string template, string expected) {
        var handlebars = Handlebars.Create();
        handlebars.Configuration.TextEncoder = new HtmlEncoder();
        dynamic templateData = new {
            title = "Welcome",
            data = JsonSerializer.Deserialize<JsonElement>(data)
        };
        var output = handlebars.Compile(template)(templateData);
        Assert.Equal(expected, output);
    }


    [InlineData(
    "{\"inbox\":{\"title\":\"Test sms encoding\",\"body\":\"Placeholder for real value\"},\"sms\":{\"title\":\"Test sms encoding\",\"body\":\"Hellooo\\n\\n&\\n\\nGoodbye\"}}",
    "SMS: {{data.sms.body}}",
    "SMS",
    "SMS: Hellooo\n\n&\n\nGoodbye")]

    [InlineData(
    "{\"inbox\":{\"title\":\"Test sms encoding\",\"body\":\"Placeholder for real value\"},\"sms\":{\"title\":\"Test sms encoding\",\"body\":\"Hellooo\\n\\n&\\n\\nGoodbye\"},\"email\":{\"title\":\"Test email encoding\",\"body\":\"Hellooo\\n\\n&\\n\\nGoodbye\"}}",
    "Email: {{data.email.body}}",
    "Email",
    "Email: Hellooo\n\n&amp;\n\nGoodbye")]

    [InlineData(
    "{\"sms\":{\"title\":\"incharge - Ολοκλήρωση Φόρτισης\",\"body\":\"Η φόρτιση στον σταθμο 50 €.\"},\"email\":{\"title\":\"Test email encoding\",\"body\":\"Hellooo\\n\\n&\\n\\nGoodbye\"}}",
    "sms: {{data.sms.body}}",
    "sms",
    "sms: Η φόρτιση στον σταθμο 50 €.")]

    [Theory]
    public static void TestHandlebarsTextEncoder(string data, string template, string channel, string expected) {
        var handlebars = Handlebars.Create();
        handlebars.Configuration.TextEncoder = HandlebarsTextEncoderFactory.Create(channel);
        dynamic templateData = new {
            title = "Welcome",
            data = JsonSerializer.Deserialize<JsonElement>(data)
        };
        var output = handlebars.Compile(template)(templateData);
        Assert.Equal(expected, output);
    }

    private const string ConcatData = "{\"uiBaseUrl\":\"https://portal.example.gr?a=1&b=2\",\"propertyInfo\":{\"code\":\"PRP-001\",\"floor\":3,\"isNew\":true}}";

    [InlineData("{{concat data.uiBaseUrl \"/my-profile/buying/\" data.propertyInfo.code \"/documents\"}}", "https://portal.example.gr?a&#x3D;1&amp;b&#x3D;2/my-profile/buying/PRP-001/documents")]
    [InlineData("{{> text_link url=(concat data.uiBaseUrl \"/my-profile/buying/\" data.propertyInfo.code \"/documents\") text=\"Docs\"}}", "<a href=\"https://portal.example.gr?a&#x3D;1&amp;b&#x3D;2/my-profile/buying/PRP-001/documents\">Docs</a>")]
    [InlineData("{{> self_link path=\"/documents\"}}", "<a href=\"https://portal.example.gr?a&#x3D;1&amp;b&#x3D;2/documents\">PRP-001</a>")]
    [InlineData("[{{concat data.missing \"/x\" data.propertyInfo.missing}}]", "[/x]")]
    [InlineData("{{concat data.propertyInfo.floor \"-\" data.propertyInfo.isNew \"-\" 2.5}}", "3-true-2.5")]
    [InlineData("{{#if (concat data.missing)}}TRUE{{else}}FALSE{{/if}}", "FALSE")]
    [Theory]
    public void ConcatHelper(string template, string expected) {
        var handlebars = Handlebars.Create();
        handlebars.RegisterMessageHelpers();
        handlebars.Configuration.TextEncoder = HandlebarsTextEncoderFactory.Create("Email");
        handlebars.RegisterTemplate("text_link", "<a href=\"{{url}}\">{{text}}</a>");
        handlebars.RegisterTemplate("self_link", "<a href=\"{{concat data.uiBaseUrl path}}\">{{data.propertyInfo.code}}</a>");
        dynamic templateData = new {
            data = JsonSerializer.Deserialize<JsonElement>(ConcatData)
        };
        var output = handlebars.Compile(template)(templateData);
        Assert.Equal(expected, output);
    }

    [Fact]
    public void JsonNumbersUseInvariantFormat() {
        var previousCulture = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("el-GR");
            const string json = "{\"number\":125.5,\"nested\":{\"number\":125.5}}";
            var handlebars = Handlebars.Create();
            handlebars.Configuration.FormatProvider = CultureInfo.InvariantCulture;
            var template = handlebars.Compile("{{data.number}}/{{data.nested.number}}");
            var element = JsonSerializer.Deserialize<JsonElement>(json);
            var expando = JsonSerializer.Deserialize<ExpandoObject>(json, JsonSerializerOptionDefaults.GetDefaultSettings());
            Assert.Equal("125.5/125.5", template(new { data = element }));
            Assert.Equal("125.5/125.5", template(new { data = expando }));
        } finally {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private const string RenderingData = """
        {"firstName":"Ada","meta":{"a":"nested"},"items":[{"title":"first"},{"title":"second"}],
         "words":["one","two"],"object":{"alpha":"A","beta":"B"},"falseValue":false,"zero":0,
         "empty":"","nullValue":null,"emptyArray":[],"trueValue":true,"number":5,"text":"yes"}
        """;

    [Theory]
    [InlineData("{{contact.firstName}}/{{data.meta.a}}", "Ada/nested")]
    [InlineData("{{#each data.items}}{{@index}}:{{title}};{{/each}}", "0:first;1:second;")]
    [InlineData("{{#each data.words}}{{@index}}:{{this}};{{/each}}", "0:one;1:two;")]
    [InlineData("{{#each data.object}}{{@key}}:{{this}};{{/each}}", "alpha:A;beta:B;")]
    [InlineData("{{#with data.meta}}{{a}}{{/with}}/{{data.items.[1].title}}", "nested/second")]
    [InlineData("[{{data.missing}}][{{data.meta.missing}}][{{contact.missing.name}}]", "[][][]")]
    [InlineData("{{#if data.falseValue}}T{{else}}F{{/if}}{{#if data.zero}}T{{else}}F{{/if}}{{#if data.empty}}T{{else}}F{{/if}}{{#if data.nullValue}}T{{else}}F{{/if}}{{#if data.emptyArray}}T{{else}}F{{/if}}", "FFFFF")]
    [InlineData("{{#if data.trueValue}}T{{else}}F{{/if}}{{#if data.number}}T{{else}}F{{/if}}{{#if data.text}}T{{else}}F{{/if}}{{#if data.items}}T{{else}}F{{/if}}{{#if data.meta}}T{{else}}F{{/if}}", "TTTTT")]
    [InlineData("{{> greeting}}|{{#> layout}}{{data.meta.a}}{{/layout}}", "Hello Ada|<main>nested</main>")]
    public void JsonAndInboxExpandoRenderIdentically(string template, string expected) {
        var handlebars = Handlebars.Create();
        handlebars.RegisterTemplate("greeting", "Hello {{contact.firstName}}");
        handlebars.RegisterTemplate("layout", "<main>{{> @partial-block}}</main>");
        var element = JsonSerializer.Deserialize<JsonElement>(RenderingData);
        var expando = JsonSerializer.Deserialize<ExpandoObject>(RenderingData, JsonSerializerOptionDefaults.GetDefaultSettings());

        foreach (var value in new object?[] { element, expando }) {
            var output = handlebars.Compile(template)(new { contact = value, data = value });
            Assert.Equal(expected, output);
        }
    }
}

