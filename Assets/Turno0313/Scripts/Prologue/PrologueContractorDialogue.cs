namespace Turno0313 {
 // Cue boundaries follow the pauses of the original Centrum recording (39.157 s).
 internal static class PrologueContractorDialogue {
  internal const string ResourcePath="Audio/Prologo/ContratistaCentrum";
  internal const float Duration=39.15755f;
  static readonly float[] starts={0,5.14f,8.98f,13.22f,15.62f,20.72f,23.52f,27.98f,31.14f,34.02f,37.8f};
  static readonly string[] lines={
   "Salcedo… bienvenido al edificio Centrum. Estamos felices de poder contar contigo.",
   "Mira, te dejé unas cositas encima del escritorio que te serán útiles.",
   "Primero, recoge las llaves del escritorio; abren la sala de reuniones.",
   "Si detectas algo extraño, lo anotas.",
   "El anterior dueño había mencionado que, por motivos desconocidos, este edificio se había clausurado…",
   "¿Suicidios, creo que dijo? No recuerdo.",
   "Suena más como excusa para demoler este lugar y que nadie más trabaje o viva aquí.",
   "En fin. Lleva la libreta y la linterna del escritorio.",
   "Después abre la sala de reuniones y revísala.",
   "Vuelve a la entrada cuando termines y listo, habrás pasado tu prueba.",
   "Estaré en contacto contigo."
  };
  internal static string At(float time){
   int index=0;while(index<starts.Length-1&&time>=starts[index+1])index++;
   return "Contratista: "+lines[index];
  }
 }
}
