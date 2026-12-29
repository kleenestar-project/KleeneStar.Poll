using KleeneStar.Core.WebAttribute;
using KleeneStar.Model.Entities;
using System.Reflection;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Poll.Test.WebIdentity
{
    /// <summary>
    /// Tests which endpoints of the polls a personal access token may write through, and with
    /// which scope. That a token without the scope is refused is tested in the core
    /// (<c>UnitTestAccessTokenWriteScope</c>).
    /// </summary>
    public class UnitTestPollWriteScope
    {
        /// <summary>
        /// The endpoints name the scope of their area; every endpoint not listed is closed to the
        /// writes of a token.
        /// </summary>
        [Fact]
        public void EndpointsNameTheScopeOfTheirArea()
        {
            string[] expected =
            [
                "Poll._objectkey_.Close " + AccessTokenScope.WriteTickets,
                "Poll._objectkey_.Index " + AccessTokenScope.WriteTickets,
                "Poll._objectkey_.Reopen " + AccessTokenScope.WriteTickets,
                "Poll._objectkey_.Vote " + AccessTokenScope.WriteTickets,
                "Polls._workspacekey_.Index " + AccessTokenScope.WriteTickets
            ];

            var actual = typeof(global::KleeneStar.Poll.PollHub).Assembly.GetTypes()
                .Where(x => x.IsClass && x.IsSealed && x.IsPublic && typeof(IRestApi).IsAssignableFrom(x))
                .Select(x => (Name: x.FullName.Replace("KleeneStar.Poll.WWW.Api._1_.", string.Empty), x.GetCustomAttribute<WriteScopeAttribute>(false)?.Scope))
                .Where(x => x.Scope is not null)
                .Select(x => $"{x.Name} {x.Scope}")
                .Order(StringComparer.Ordinal);

            Assert.Equal(expected.Order(StringComparer.Ordinal), actual);
        }
    }
}
