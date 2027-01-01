using NUnit.Framework;

// Chat entre amigos (issues #67 y #209): limpieza/límite del cliente e historial en memoria
// con mensajes sin leer. La parte de servidor se prueba en Backend (ChatTests).
public class ChatClientTests
{
    [SetUp]
    public void SetUp() => ChatSessionStore.ClearAll();

    [Test]
    public void Clean_QuitaControlYEspaciosSeguidos()
    {
        Assert.AreEqual("hola amigo", ChatClientRules.Clean("  hola\u0007 \n\t amigo  "));
        Assert.IsNull(ChatClientRules.Clean("   "));
        Assert.IsNull(ChatClientRules.Clean(null));
    }

    [Test]
    public void Clean_RecortaAlLimiteDelServidor()
    {
        string clean = ChatClientRules.Clean(new string('a', ChatClientRules.MaxMessageLength + 50));
        Assert.AreEqual(ChatClientRules.MaxMessageLength, clean.Length);
    }

    [Test]
    public void SinLeer_CuentaHastaAbrirLaConversacion()
    {
        ChatSessionStore.AddIncoming("amigo", "hola", conversationOpen: false);
        ChatSessionStore.AddIncoming("amigo", "que tal", conversationOpen: false);
        Assert.AreEqual(2, ChatSessionStore.Unread("amigo"));

        ChatSessionStore.MarkRead("amigo");
        Assert.AreEqual(0, ChatSessionStore.Unread("amigo"));

        ChatSessionStore.AddIncoming("amigo", "con el panel abierto", conversationOpen: true);
        Assert.AreEqual(0, ChatSessionStore.Unread("amigo"));
        Assert.AreEqual(3, ChatSessionStore.Lines("amigo").Count);
    }

    [Test]
    public void Historial_SeparaPorAmigoYMarcaLosPropios()
    {
        ChatSessionStore.AddOwn("amigo", "hola");
        ChatSessionStore.AddIncoming("otro", "hey", conversationOpen: false);

        Assert.AreEqual(1, ChatSessionStore.Lines("amigo").Count);
        Assert.IsTrue(ChatSessionStore.Lines("amigo")[0].Mine);
        Assert.AreEqual(1, ChatSessionStore.Lines("otro").Count);
        Assert.IsFalse(ChatSessionStore.Lines("otro")[0].Mine);
        Assert.AreEqual(0, ChatSessionStore.Unread("amigo"));
    }

    [Test]
    public void ClearAll_VaciaHistorialYSinLeer()
    {
        ChatSessionStore.AddIncoming("amigo", "hola", conversationOpen: false);
        ChatSessionStore.ClearAll();
        Assert.AreEqual(0, ChatSessionStore.Lines("amigo").Count);
        Assert.AreEqual(0, ChatSessionStore.Unread("amigo"));
    }
}
