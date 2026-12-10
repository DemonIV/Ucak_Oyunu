using System.IO;
using NUnit.Framework;
using UcakOyunu.Meta;

namespace UcakOyunu.Tests
{
    public sealed class SaveServiceTests
    {
        private string _directory;
        private SaveService _save;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "UcakOyunuTests_" + System.Guid.NewGuid().ToString("N"));
            _save = new SaveService(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        [Test]
        public void NoFile_CreatesNewProfileWithStartingCoins()
        {
            var profile = _save.Load(150, out var status);
            Assert.That(status, Is.EqualTo(SaveLoadStatus.New));
            Assert.That(profile.coins, Is.EqualTo(150));
            Assert.That(profile.ownedAircraft, Has.Member(PlayerProfile.StarterAircraftId));
        }

        [Test]
        public void SaveAndLoad_RoundTrip()
        {
            var profile = PlayerProfile.CreateNew(0);
            profile.coins = 1234;
            profile.level = 4;
            profile.ownedAircraft.Add("dogan");
            profile.selectedAircraftId = "dogan";
            profile.courses.Add(new CourseProgressEntry { courseId = "bir", bestStars = 2, bestTime = 41.5f, completed = true });
            _save.Save(profile);

            var loaded = _save.Load(0, out var status);
            Assert.That(status, Is.EqualTo(SaveLoadStatus.Loaded));
            Assert.That(loaded.coins, Is.EqualTo(1234));
            Assert.That(loaded.level, Is.EqualTo(4));
            Assert.That(loaded.selectedAircraftId, Is.EqualTo("dogan"));
            Assert.That(loaded.courses[0].bestTime, Is.EqualTo(41.5f));
        }

        [Test]
        public void TamperedFile_FallsBackToBackup()
        {
            var profile = PlayerProfile.CreateNew(0);
            profile.coins = 100;
            _save.Save(profile); // ana dosya
            profile.coins = 200;
            _save.Save(profile); // önceki → .bak, yeni → ana

            // Elle coin arttırma denemesi: imza artık tutmaz.
            string text = File.ReadAllText(_save.FilePath);
            File.WriteAllText(_save.FilePath, text.Replace("200", "999999"));

            var loaded = _save.Load(0, out var status);
            Assert.That(status, Is.EqualTo(SaveLoadStatus.RecoveredFromBackup));
            Assert.That(loaded.coins, Is.EqualTo(100));
        }

        [Test]
        public void CorruptFileWithoutBackup_ResetsProfile()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_save.FilePath, "{bozuk json");
            var loaded = _save.Load(50, out var status);
            Assert.That(status, Is.EqualTo(SaveLoadStatus.ResetCorrupted));
            Assert.That(loaded.coins, Is.EqualTo(50));
        }
    }
}
