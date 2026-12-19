namespace FantasyFootball.Api.Composition;

internal static class EndpointProblems
{
    public static IResult NotFound(string detail, string errorType) =>
        Results.Problem(
            title: "Resource not found",
            detail: detail,
            statusCode: StatusCodes.Status404NotFound,
            extensions: new Dictionary<string, object?> { ["errorType"] = errorType }
        );
}
