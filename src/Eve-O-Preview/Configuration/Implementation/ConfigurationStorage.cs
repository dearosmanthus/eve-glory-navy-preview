using System.IO;
using Newtonsoft.Json;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	class ConfigurationStorage : IConfigurationStorage
	{
		public const string CONFIGURATION_FILE_NAME = "EVE-O-Preview.json";
		private readonly IAppConfig _appConfig;
		private readonly IThumbnailConfiguration _thumbnailConfiguration;

		public ConfigurationStorage(IAppConfig appConfig, IThumbnailConfiguration thumbnailConfiguration)
		{
			this._appConfig = appConfig;
			this._thumbnailConfiguration = thumbnailConfiguration;
		}

		public void SetConfigurationFilename(string filename) {
			this._appConfig.ConfigFileName = filename;
		}

		public void Load()
		{
			string filename = this.GetConfigFileName();

			if (!File.Exists(filename))
			{
				this._thumbnailConfiguration.EnsureCycleGroups();
				return;
			}

			string rawData = File.ReadAllText(filename);

			JsonSerializerSettings jsonSerializerSettings = new JsonSerializerSettings()
			{
				ObjectCreationHandling = ObjectCreationHandling.Replace
			};

			// These options were introduced by the custom build. Reset them before
			// populating so switching to an older profile does not inherit values from
			// the profile that was active immediately before it.
			HotkeySettingsSnapshot.Capture(new ThumbnailConfiguration()).Restore(this._thumbnailConfiguration);
			this._thumbnailConfiguration.KeepMinimizedClientsLive = false;

			// StageHotkeyArraysToAvoidDuplicates(rawData);

			JsonConvert.PopulateObject(rawData, this._thumbnailConfiguration, jsonSerializerSettings);

			// Validate data after loading it
			this._thumbnailConfiguration.ApplyRestrictions();
		}

		public void Save() => this.TrySave();

		public bool TrySave()
		{
			this._thumbnailConfiguration.EnsureCycleGroups();
			string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
			string filename = this.GetConfigFileName();

			try
			{
				File.WriteAllText(filename, rawData);
				return true;
			}
			catch (System.Exception error) when (error is IOException || error is System.UnauthorizedAccessException)
			{
				return false;
			}
		}

		private string GetConfigFileName()
		{
			return string.IsNullOrEmpty(this._appConfig.ConfigFileName) ? ConfigurationStorage.CONFIGURATION_FILE_NAME : this._appConfig.ConfigFileName;
		}
	}
}
