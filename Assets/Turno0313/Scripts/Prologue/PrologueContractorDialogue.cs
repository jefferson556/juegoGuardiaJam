namespace Turno0313 {
 // Cue boundaries follow the pauses of the original Centrum recording (39.157 s).
 internal static class PrologueContractorDialogue {
  internal const string ResourcePath="Audio/Prologo/ContratistaCentrum";
  internal const float Duration=39.15755f;
  internal static string At(float time) => "Contratista: " + DemoLanguage.Line("contractor", time);
 }
}
