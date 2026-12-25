namespace Fomoxa.Relay
{
    public interface IPlayerKeyStore
    {
        byte[]? Load(string appId);

        void Save(string appId, byte[] key);

        void Delete(string appId);
    }
}
