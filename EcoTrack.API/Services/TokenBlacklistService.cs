namespace EcoTrack.API.Services
{
    public interface ITokenBlacklistService
    {
        void AddTokenToBlacklist(string jti);
        bool IsTokenBlacklisted(string jti);
    }

    public class TokenBlacklistService : ITokenBlacklistService
    {
        private readonly HashSet<string> _blacklistedTokens = new();

        public void AddTokenToBlacklist(string jti)
        {
            _blacklistedTokens.Add(jti);
        }

        public bool IsTokenBlacklisted(string jti)
        {
            return _blacklistedTokens.Contains(jti);
        }
    }

}
