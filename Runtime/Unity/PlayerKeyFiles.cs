using System;
using System.IO;

namespace Fomoxa.Relay
{
    public sealed class PlayerKeyFiles : IPlayerKeyStore
    {
        private readonly string directory;

        public PlayerKeyFiles(string directory)
        {
            this.directory = directory;
        }

        public byte[]? Load(string appId)
        {
            string path = PathOf(appId);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        public void Save(string appId, byte[] key)
        {
            Directory.CreateDirectory(directory);
            string path = PathOf(appId);
            string written = path + ".new";
            File.WriteAllBytes(written, key);
            if (File.Exists(path))
            {
                File.Replace(written, path, null);
            }
            else
            {
                File.Move(written, path);
            }
        }

        public void Delete(string appId)
        {
            string path = PathOf(appId);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private string PathOf(string appId) => Path.Combine(directory, Uri.EscapeDataString(appId) + ".player");
    }
}
