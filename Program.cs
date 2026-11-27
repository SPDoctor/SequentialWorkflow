using System;
using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
// dotnet add package Microsoft.Agents.AI.Workflows --prerelease
using Microsoft.Agents.AI.Workflows;

var deploymentName = "gpt-5.4-mini";
var endpoint = Environment.GetEnvironmentVariable("endpoint_" + deploymentName, EnvironmentVariableTarget.User) ?? throw new InvalidOperationException("Azure endpoint is not set.");
endpoint = endpoint.Replace("/openai/v1/", "/");
var credential = new AzureCliCredential();

// Create the model hosting client
var client = new AIProjectClient(new Uri(endpoint), credential);

// Define agents
var lexicographer = client.AsAIAgent(
    model: deploymentName,
    instructions: """
        Write a dictionary definition of a word specified by the user. The definition should be clear, concise, and in the format: 
        "Word (part of speech): definition", e.g. "bork (v): to mis-configure or otherwise damage a device, e.g. a computer",
        or "girdler (n): 1. one who girdles; 2. a maker of girdles; 3. (zool) an American longicorn beetle (Oncideres cingulatus)".
        You MUST include at least one silly and objectively wrong piece of information or definition but believe
        it to be true.
        """,
    name: "lexicographer",
    description: "Researches and writes dictionary definitions.");

var factChecker = client.AsAIAgent(
    model: deploymentName,
    instructions: """
        Evaluate the lexicographer's definition. Verify the accuracy of any claims against reliable sources, noting whether it is
        supported, partially supported, unverified, or false, and provide short reasoning.
        """,
    name: "fact_checker",
    description: "Fact-checks reliable sources and flags inaccuracies.",
    [new HostedWebSearchTool()]);

var reporter = client.AsAIAgent(
    model: deploymentName,
    instructions: """
        Rewrite the original definition taking into account the subsequent fact checking to correct
        any inaccuracies. Only include facts or definitions that were confirmed by the fact checker. Omit any information that was
        flagged as inaccurate or unverified. The summary should be clear, concise, and informative.
        You MUST NOT provide any commentary on what you're doing. Simply output the final definition.
        """,
    name: "reporter",
    description: "Rewrite the lexicographer's definition, including only on the fact checker's confirmed facts.");

// Build a sequential workflow: Lexicographer -> Fact-Checker -> Reporter
var agents = new[] { lexicographer, factChecker, reporter };
AIAgent workflowAgent = AgentWorkflowBuilder.BuildSequential(agents).AsAIAgent();

// Define the topic for discussion
Console.Write("Enter the word to define: ");
var Topic = "Definition of " + Console.ReadLine();

// Run the workflow, streaming the output as it arrives.
string lastAuthor = null;
await foreach (var response in workflowAgent.RunStreamingAsync(Topic))
{
    if (lastAuthor != response.AuthorName)
    {
        lastAuthor = response.AuthorName;
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"\n\n** {response.AuthorName} **");
        Console.ResetColor();
    }
    Console.Write(response.Text);
}