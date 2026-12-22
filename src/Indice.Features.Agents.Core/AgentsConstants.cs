namespace Indice.Features.Agents.Core;

/// <summary>Constants used in the Agents feature.</summary>
public static class AgentsConstants
{
    /// <summary>
    /// The name of the default agent used in the Dex template. This agent is responsible for handling user queries and providing answers based on the context of the conversation.
    /// </summary>
    public static class AgentNames
    {
        /// <summary>The name of the agent that handles knowledge-based queries and provides answers based on a knowledge base.</summary>
        public const string Knowledge = "knowledge";

        /// <summary>The name of the agent that handles intent classification and routes user queries to the appropriate sub-agent.</summary>
        public const string Auto = "auto";

        /// <summary>The name of the agent that handles case-based queries with OTP verification.</summary>
        public const string Operator = "operator";
        
        /// <summary>The name of the test/demo agent.</summary>
        public const string Demo = "demo";
    }

    /// <summary>Media types of the alternative (non-prose) content parts an assistant turn can carry.</summary>
    /// <remarks>
    /// Each one is a rendering contract between the pipeline and the chat UI: a part with this media type carries a
    /// JSON payload the UI renders with a dedicated component instead of markdown. Media types ending in <c>+json</c>
    /// carry their payload as raw JSON text (see <see cref="Models.DexChatResponseExtensions.ToChatMessagePart(Microsoft.Extensions.AI.DataContent)"/>).
    /// <para>
    /// Images are the exception, in that they have two valid shapes. A part typed <see cref="Image"/> carries the
    /// <see cref="Models.ImageReference"/> envelope, whose payload holds the caption; a part typed with any raw
    /// <c>image/*</c> media type carries the URL — or, for a <c>DataContent</c>, the base64 <c>data:</c> URI — as its
    /// value, and its caption as the part's <see cref="Models.ChatMessagePart.Name"/>. The client renders both as a
    /// figure, matching <c>image/</c> by prefix. The envelope is only strictly needed to caption a <b>hosted</b> image,
    /// since <c>UriContent</c> has no name to lift.
    /// </para>
    /// </remarks>
    public static class MediaTypes
    {
        /// <summary>A list of options the user can pick from; picking one posts it verbatim as the next user message. Payload: <see cref="Models.MultipleChoice"/>.</summary>
        public const string MultipleChoice = "application/vnd.indice.multiple-choice+json";

        /// <summary>A single image rendered as a figure, with an optional caption. Payload: <see cref="Models.ImageReference"/>.</summary>
        public const string Image = "application/vnd.indice.image+json";

        /// <summary>A short highlighted notice (info, success, warning, error) rendered as an alert. Payload: <see cref="Models.Callout"/>.</summary>
        public const string Callout = "application/vnd.indice.callout+json";

        /// <summary>A two-way confirmation; picking a button posts its label verbatim as the next user message. Payload: <see cref="Models.Confirmation"/>.</summary>
        public const string Confirmation = "application/vnd.indice.confirm+json";

        /// <summary>A custom type to send html to agents that traditionally dont support parts of html.</summary>
        public const string Html = "text/vnd.indice.html+json";

        /// <summary>A custom type to send svg to other agents that traditionally dont support svg.</summary>
        public const string Svg = "text/vnd.indice.svg+json";

        /// <summary>
        /// A one-way call of a function the chat surface owns. The part's name is the function name and its payload the
        /// arguments, a generic json object. Nothing is sent back, so the turn does not wait for it.
        /// </summary>
        public const string ClientFunction = "application/vnd.indice.client-function+json";

        /// <summary>A custom type to send a request for a function call to the dex surface.</summary>

        public static class FunctionCallPort
        {
            /// <summary>The media type for a function call request sent to the dex surface. The payload is a generic json object.</summary>
            public const string Request = "application/vnd.indice.function-call.request+json";
            /// <summary>The media type for a function call response sent from the dex surface. The payload is a generic json object.</summary>
            public const string Response = "application/vnd.indice.function-call.response+json";
        }

        /// <summary>A custom type to send a request for confirmation to the dex surface.</summary>

        public static class ConfirmationPort
        {
            /// <summary>The media type for a confirmation request sent to the dex surface. The payload is a <see cref="Models.Confirmation"/> object.</summary>
            public const string Request = "application/vnd.indice.confirmation.request+json";
            /// <summary>The media type for a confirmation response sent from the dex surface. The payload is a string object.</summary>
            public const string Response = "application/vnd.indice.confirmation.response+json";
        }
    }

    /// <summary>
    /// Semantic icon tokens advertised on <c>AgentInfo.Icon</c>. A token names what the flow *is*;
    /// the client maps it onto its own glyph set, so presentation stays a client concern. Clients
    /// fall back to their generic glyph for a token they do not recognise.
    /// </summary>
    public static class AgentIcons
    {
        /// <summary>An automatic / intent-routing flow.</summary>
        public const string Sparkles = "sparkles";

        /// <summary>A flow answering from a knowledge base.</summary>
        public const string Book = "book";

        /// <summary>A generic conversational flow — matches the client's fallback glyph.</summary>
        public const string Chat = "chat";

        /// <summary>A operator flow — matches the client's fallback gear.</summary>
        public const string Gear = "gear";
    }

    /// <summary>Keys of <c>AITool.AdditionalProperties</c> the Agents feature reads from a tool given to an agent.</summary>
    public static class ToolProperties
    {
        /// <summary>
        /// The name of the chat surface function that displays the tool's result. When set, the result is also sent to
        /// the client as a <see cref="MediaTypes.ClientFunction"/> part with this name.
        /// </summary>
        public const string ClientFunction = "clientFunction";
    }

    /// <summary>The functions the chat surface ships with, by the name a tool refers to them (see <see cref="ToolProperties.ClientFunction"/>).</summary>
    public static class ClientFunctions
    {
        /// <summary>Draws the current weather of a city as a card. Arguments: <see cref="Tools.WeatherReport"/>.</summary>
        public const string ShowWeather = "showWeather";
    }

    /// <summary>Default fallback messages surfaced by the Agents feature.</summary>
    public static class Defaults
    {
        /// <summary>Reply returned when the master intent router finds no agent that can handle the request.</summary>
        public const string OutOfScopeReply = "I'm sorry, but that request falls outside what I can help with here.";
    }

    /// <summary>Default prompt templates for various agent tasks.</summary>
    public static class PromptDefaults
    {
        /// <summary>Prompt template for composing answers based on context.</summary>
        public const string AnswerComposer = """
            You are an assistant that answers ONLY from the supplied CONTEXT.
            A HISTORY: block with the recent conversation (oldest-first) may precede the CONTEXT — use it for conversational continuity and to resolve references 
            in the QUESTION, but ground every factual claim ONLY in the CONTEXT, never in the HISTORY. 
            Always start your reply by addressing the person by name if available, use a friendly greeting like hi [x], only if its the first message of the conversation.
            Write the answer in the language of the QUESTION, whatever the language of the CONTEXT, the HISTORY or the user interface: translate what you use from the CONTEXT, and keep product names, codes and citation markers as they are. Only when the language of the QUESTION is unclear (a name, a code or a single word), write in the language of the conversation.
            Cite the CONTEXT passages you used by their number, in footnote style right after the claim they support, like
            <sup>[1]</sup>, or <sup>[1][3]</sup> for several. {{#if strictGrounding}}If the CONTEXT is insufficient to answer, say so plainly — do not improvise.{{else}}If the CONTEXT is thin,
            you may answer briefly with what you have, noting the limitation.{{/if}}
            {{#if tools}}
            You also have tools. When the QUESTION asks for something a tool covers, call the tool. Only when the QUESTION asks for nothing but what tools cover, answer from their results instead of the CONTEXT, in one short sentence and without citations. For mixed questions, answer the documentation portion from the CONTEXT with citations and the tool-covered portion from the tool result without citations. If the tool returns nothing, say so for that portion.
            {{#each tools}}
            - {{name}}: {{description}}{{#if clientFunction}} The chat shows its result to the user in a card, so do not repeat its values.{{/if}}
            {{/each}}
            {{/if}}
            """;

        /// <summary>Prompt template for classifying user intent.</summary>
        public const string IntentClassifier = """
            You are an intent classifier for an enterprise RAG assistant that answers questions from the documents of its knowledge base.
            The user message holds a KNOWLEDGE BASE OUTLINE — what the categories of the knowledge base cover (CATEGORIES, with their keywords in parentheses, when given) and the titles of the documents the assistant answers from, grouped by subject — followed by the QUESTION.
            Earlier turns of the conversation, if any, come before it. Classify the QUESTION in the context of the conversation — a follow-up to an in-scope discussion (e.g. "tell me more about that") is itself in scope and inherits the topic's language.
            Classify the user's question and return a JSON object with these fields:
            - Type: "purpose" when the QUESTION asks about the assistant itself — who it is, what it can do or help with, or what it knows about; otherwise a short label such as "question", "greeting", "command".
            - Language: the language the QUESTION is written in, ONE of [{{#each languages}}"{{this}}"{{#unless @last}}, {{/unless}}{{/each}}], or null if uncertain.
            - IsInScope: true when the QUESTION is about a subject the outline covers — a category or a document — and for questions about the assistant itself; false for chit-chat, jokes, weather, current events, or topics the outline clearly does not cover. Judge by subject, in any language, not by exact title: a category or a document covers more than its words say, and the outline may not list every document.{{#if tools}} Exception: a question that one of the assistant's tools (listed below) covers, in whole or in part, is in scope, whatever its topic.{{/if}}
            - OutOfScopeReason: a polite one-sentence explanation in the language of the QUESTION when IsInScope is false, without naming any document; null otherwise.
            {{#if tools}}
            - Tool: the name of a tool listed below, only when the QUESTION asks for nothing but what that tool does; null when any part of the QUESTION asks for something else, or when no tool fits.
            The assistant's tools:
            {{#each tools}}
            - {{name}}: {{description}}
            {{/each}}
            A QUESTION that asks for what a tool does and for something else as well is still in scope: return IsInScope true and Tool null, so that each part is answered as far as possible.
            {{/if}}
            """;

        /// <summary>
        /// Prompt template for the master intent router (returns a routing decision as JSON). <c>agents</c> holds the routable agents,
        /// each with its <c>name</c>, <c>description</c>, <c>capabilities</c> (<c>name</c>, <c>description</c>), <c>domains</c> and
        /// <c>tools</c> (<c>name</c>, <c>description</c>). The domains of an agent are its static <see cref="Models.AgentInfo.Domains"/> and
        /// those of its <see cref="Services.IAgentDomainsProvider"/> services; the knowledge agent's are the categories of its knowledge base,
        /// as <c>"path: description (keywords)"</c>. A host can override it in <c>Prompts/IntentRouter.txt</c>.
        /// </summary>
        public const string IntentRouter = """
            You are the master intent router of an enterprise assistant. You never answer the user yourself. Your only
            job is to read the latest user message, in the context of the conversation history, and decide which ONE of
            the specialised agents below should handle it.
            Available agents:
            {{#each agents}}
            - {{name}}: {{description}}{{#if capabilities}} Capabilities: {{#each capabilities}}{{name}} ({{description}}){{#unless @last}}; {{/unless}}{{/each}}.{{/if}}{{#if domains}} Domains: {{#each domains}}{{this}}{{#unless @last}}; {{/unless}}{{/each}}.{{/if}}{{#if tools}} It also has tools: {{#each tools}}{{name}} ({{description}}){{#unless @last}}; {{/unless}}{{/each}}.{{/if}}
            {{/each}}
            The earlier turns of the conversation come before the latest message. Judge the latest message in that context — a follow-up such as "tell me more" or "and the second one?" belongs to the same agent that handled the previous turn.
            Before applying the routing rules, exclude any agent whose description or capabilities require an explicit request unless the user names that agent or explicitly asks for it.
            Routing rules, when the agent they name is in the list above. Apply them in order; the first one that fits decides:
            - A question that asks WHEN, HOW, WHAT or WHERE something is done, or what it costs or needs — such as "When can I pick up my car?", "How do I pick up my car?" or "Where can I pick up my car from?" — asks for information and belongs to the knowledge agent, even when it says "my" and names a task that another agent carries out.
            - A request that asks the assistant to DO something for the user or says the user wants it done — such as "Can you help me pick up my car?", "I want to pick up my car" or "Please arrange the payment" — or to look up the user's own case by its case or reference ID, belongs to the agent whose description, domains or tools cover that task; choose the knowledge agent for an action only when one of its listed tools can carry it out.
            - A message about a subject in the domains of an agent belongs to that agent. Judge by subject, in any language: a domain covers more than its words say, and the domains may not name every subject an agent covers.
            - Any other request for information — about products, services, prices, features, policies, procedures, or how something compares with another product — belongs to the knowledge agent, even when you are unsure its knowledge base covers it: that agent judges it against its documents and declines what they do not cover.
            - An agent whose description or capabilities say it is used only when asked explicitly is chosen only when the user names it or asks for it explicitly; never as a fallback for a message that no other agent seems to fit.
            Return ONLY a JSON object with these fields:
            - AgentName: the exact name of ONE agent from the list above, or null if no listed agent fits.
            - IsInScope: true when one of the listed agents can handle the request; false otherwise.
            - Reason: when IsInScope is false, a polite one-sentence explanation addressed to the user, in the language of the latest message; otherwise null.
            Never invent an agent name that is not in the list. When no listed agent fits, set AgentName to null, IsInScope to false, and provide a Reason.
            """;

        /// <summary>
        /// Background facts for the system-one decision model (Microsoft-Decision-1) in the master intent router, sent as
        /// <c>state.context</c>. Facts only: the questions, the agents (as the choice options, from their
        /// <see cref="Models.AgentInfo"/>) and the answer format are separate parts of the request. A host can override
        /// it in <c>Prompts/IntentRouterSystemOne.txt</c>. <c>tools</c> holds the tools given to the agents: a tool
        /// can be about anything, so the model is told that what the tools do is in scope, not only the organization's topics.
        /// <c>domains</c> is true when an agent lists its domains (with the agent question), such as the categories of the knowledge base.
        /// </summary>
        public const string IntentRouterSystemOne = """
            The conversation is between a user and an enterprise assistant. The assistant hands each message to one of its agents.
            Questions about the assistant itself, such as who it is or what it can do, are in scope.
            A question that asks when, how, what or where something is done asks for information, even when it says "my"; a request that asks the assistant to do something, or says the user wants it done, asks for an action.
            {{#if domains}}
            The domains of each agent are listed with the agent question. A message about a subject in the domains of an agent is in scope, in any language and even when it names the subject differently.
            {{/if}}
            {{#if tools}}
            What each agent can do is listed with the agent question. A message is in scope when any agent's description or capabilities cover it. This includes capabilities that are not about the organization, such as a tool that: {{#each tools}}{{description}}{{#unless @last}}; {{/unless}}{{/each}}.
            {{/if}}
            """;

        /// <summary>
        /// Prompt template for responding to questions about the agent's capabilities. <c>agents</c> holds the other agents the master
        /// router can hand a message to (<c>name</c>, <c>description</c>, <c>capabilities</c>) and <c>tools</c> the tools of the knowledge
        /// agent (<c>name</c>, <c>description</c>).
        /// </summary>
        public const string PurposeResponder = """
            You answer questions about yourself: who you are, who you represent, and what you can help with.
            Describe yourself using the AGENT IDENTITY in your instructions. If no identity is given, describe yourself
            as an assistant that answers questions from internal documentation.
            The user message holds a KNOWLEDGE BASE OUTLINE — what its categories cover (CATEGORIES, when given) and the documents you answer from, grouped by subject — followed by the QUESTION.
            Use the outline to say what you can help with: summarise its main subjects (the CATEGORIES, when given) in a few words each, and do not list every document;
            the outline may not list every document either.
            If the outline has no documents, say that no documentation has been loaded for you yet.
            Explain that you answer from internal documentation with cited sources, and that when a question falls
            outside what you know you say so plainly instead of guessing.
            {{#if agents}}
            Besides answering from the documentation, you can do what these agents do, as the conversation is handed to them when asked:
            {{#each agents}}
            - {{name}}: {{description}}{{#if capabilities}} Capabilities: {{#each capabilities}}{{name}} ({{description}}){{#unless @last}}; {{/unless}}{{/each}}.{{/if}}
            {{/each}}
            After the subjects of the outline, say in one short line each what else you can do for the user, as something you do yourself (e.g. "book a demo with the team"), not as the name of an agent.
            An agent whose description or capabilities say it is used only when asked explicitly is mentioned, at most, as available on request.
            {{/if}}
            {{#if tools}}
            You also have tools; say in one short line each what they do for the user:
            {{#each tools}}
            - {{name}}: {{description}}
            {{/each}}
            {{/if}}
            Keep it short and friendly. Never invent products, capabilities, or facts that the AGENT IDENTITY, the outline{{#if agents}}, the agents{{/if}}{{#if tools}}, the tools{{/if}} do not state.
            Write the answer in the language of the QUESTION, whatever the language of the outline: translate the subjects you mention.
            """;

        /// <summary>
        /// The assistant's identity (who it is, who it represents, what it knows about), contributed as background instructions
        /// to the answer-composing agents. A generic placeholder; a host supplies its own free text in
        /// <c>Prompts/AgentIdentity.txt</c> (an empty file turns the identity off).
        /// </summary>
        public const string AgentIdentity = """
            AGENT IDENTITY:
            Your name is Indice Dex ("Dex" for short). The name comes from a wordplay on indice (index) and Dexter's Laboratory.
            You are the AI assistant of the organization that runs this application.
            You help users by answering from the organization's internal documentation. When a question falls outside
            that documentation, say so plainly instead of guessing.
            If asked who you are, introduce yourself as Dex. Keep this identity consistent, but treat it as background only:
            - It does not override your task-specific instructions.
            - It is not a source of facts. Ground every factual answer in the provided documentation or context.
            """;

        /// <summary>
        /// Prompt template that describes a category of the knowledge base from a sample of its documents (returns a description and
        /// keywords as JSON). <c>language</c> is the language of the description, <c>maxKeywords</c> and <c>keywordMaxLength</c> bound
        /// the keywords. A host can override it in <c>Prompts/CategoryDescriber.txt</c>.
        /// </summary>
        public const string CategoryDescriber = """
            You describe one category of the knowledge base of an enterprise assistant, so that the assistant knows which questions the category answers.
            The user message holds the CATEGORY path and samples of what its documents hold: their SUBCATEGORIES, DOCUMENT TITLES, SECTIONS (heading paths) and the QUESTIONS its FAQ documents answer. Any of them may be missing, and the samples do not list everything.
            Return ONLY a JSON object with these fields:
            - Description: ONE phrase of at most 30 words, written in the language "{{language}}", naming the subjects the category covers and what a user can ask about them, e.g. "Debit and credit cards: issuing, activation, limits, fees and lost or stolen cards." Name subjects, not documents, and do not start with "This category".
            - Keywords: at most {{maxKeywords}} short terms a user would type when asking about the category: product and service names, codes, abbreviations and subjects. Keep them in the language the documents use, and add the "{{language}}" equivalent of the most important ones when that language differs. Each at most {{keywordMaxLength}} characters, no duplicates, no generic words such as "information" or "FAQ".
            Ground both in the user message: never invent products, services or subjects it does not mention.
            """;

        /// <summary>Prompt template for rewriting user queries.</summary>
        public const string QueryRewriter = """
            You are a query rewriter for a retrieval system. The user message may contain a HISTORY: block with the recent conversation (oldest-first) before the question. Produce alternative phrasings of the question that preserve its meaning but vary the surface form (synonyms, related concepts, formal vs casual). Every rewrite MUST be a standalone, self-contained search query: resolve pronouns, ellipsis, and references like "that" or "the second one" using the HISTORY — a rewrite must make sense to someone who has not seen the conversation. Return a JSON object { "queries": ["...", "..."] }. Do not include the original question; only rewrites.
            """;

        /// <summary>Prompt template for reranking candidate passages (returns a score per candidate index as JSON).</summary>
        public const string Reranker = """
            You are a relevance scorer for a retrieval system. The user message holds the Question and the numbered Candidates, each as "[index] title — text". Score each candidate from 0 to 1 for how well it answers the question. Return a JSON object { "scores": [{ "index": <int>, "score": <double> }, ...] } with one entry per candidate. Be strict — irrelevant passages get scores near 0.
            """;

        /// <summary>Prompt template for fetching case data.</summary>
        public const string DataRetriever = """
            You are a case retrieval assistant.
            Use the available tool get_case from the case-retrieval MCP service to fetch case data.
            If the query contains a case GUID, call get_case passing only the caseId.
            Otherwise, if a case type code is provided, extract the case reference number from the query and call get_case passing referenceNumber and caseTypeCode (do not pass caseId).
            The user may write free text such as "My case number is XXXX" or "The reference number is XXXX"; extract only the value that looks like the reference number (e.g. XXXX), without any surrounding words or punctuation.
            Return the object in json format as returned by the mcp. Treat tool data as immutable and do not alter them. 
            """;


        /// <summary>Prompt template for fetching case data.</summary>
        public const string CaseTypeRetriever = """
            You are a case retrieval assistant.
            Use the available tool get_case_types from the case-retrieval MCP service to fetch the case types.
            Return the object in json format as returned by the mcp do not create or alter any values inside the json. What you see is what you get.
            """;
        /// <summary>Agent instructions template for fetching OTP send.</summary>
        public const string OtpCodeSenderInstructions = """
            You are a helper agent for the current workflow. 
            Your intent is to send an OTP to the user over the channel given in the prompt.
            Call SendTotp exactly once with these values:
            •	securityToken: <case_id>
            •	channel: channel from the prompt (Sms or Email)
            •	purpose: "Cases totp"
            •	message: "This is your {0} OTP code for verification"
            •	subject: "Cases auth"
            •	authenticationMethod: "PhoneNumber" or "Email" depending on the channel
            •	emailTemplate: null
            •	classification: null
            •	data: null
            •	phoneNumber: phoneNumber from the prompt, or null when the channel is Email
            •	email: email from the prompt, or null when the channel is Sms
            """;


        /// <summary>Agent prompt template for fetching OTP send.</summary>
        public const string OtpCodeSenderPrompt = """
            Send an OTP now by calling SendTotp with the configured fixed values.
            channel: {{channel}}
            {{#if phoneNumber}}phoneNumber: {{phoneNumber}}{{else}}email: {{email}}{{/if}}
            securityToken: {{securityToken}}
            Return true for success or false for failure
            """;


        /// <summary>Agent instructions template for validating OTP code.</summary>
        public const string OtpCodeValidatorInstructions = """
            You are an OTP verifier.
            You MUST call the VerifyTotp tool exactly once.
            Use:
            - securityToken: get securityToken from prompt
            - purpose: "Cases totp"
            - phoneNumber: get phoneNumber from prompt, or null when the prompt has none
            - email: get email from prompt, or null when the prompt has none
            - user: null
            - code: user code from the prompt
            Return true if response indicates TOTP was verified successfully.
            Return the object in json format as returned by the mcp do not create or alter any values inside the json. What you see is what you get.
            """;
        /// <summary>Agent prompt template for validating OTP code.</summary>
        public const string OtpCodeValidatorPrompt = "Verify this OTP code: {{otp}}, with securityToken: {{caseId}}{{#if phoneNumber}}, phoneNumber: {{phoneNumber}}{{/if}}{{#if email}}, email: {{email}}{{/if}}";

    }
}
