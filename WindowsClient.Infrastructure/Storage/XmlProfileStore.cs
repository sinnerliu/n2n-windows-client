using System;
using System.IO;
using System.Xml.Serialization;
using WindowsClient.Core.Interfaces;
using WindowsClient.Core.Models;

namespace WindowsClient.Infrastructure.Storage
{
    public sealed class XmlProfileStore : IProfileStore
    {
        private readonly string rootPath;
        private readonly string configDirectoryPath;
        private readonly string configPath;
        private readonly XmlSerializer serializer = new XmlSerializer(typeof(ClientConfigModel));

        public XmlProfileStore(string rootPath)
        {
            this.rootPath = rootPath;
            configDirectoryPath = Path.Combine(rootPath, "config");
            configPath = Path.Combine(configDirectoryPath, "client-config.xml");
        }

        public ClientConfigModel Load()
        {
            if (!File.Exists(configPath))
            {
                return new ClientConfigModel();
            }

            try
            {
                using (var stream = File.OpenRead(configPath))
                {
                    var config = (ClientConfigModel)serializer.Deserialize(stream);
                    return config ?? new ClientConfigModel();
                }
            }
            catch
            {
                return new ClientConfigModel();
            }
        }

        public void Save(ClientConfigModel config)
        {
            Directory.CreateDirectory(configDirectoryPath);

            var tempPath = Path.Combine(configDirectoryPath, string.Format("client-config.{0:N}.tmp", Guid.NewGuid()));
            using (var stream = File.Create(tempPath))
            {
                serializer.Serialize(stream, config);
            }

            if (File.Exists(configPath))
            {
                File.Delete(configPath);
            }

            File.Move(tempPath, configPath);
        }
    }
}
