using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Serveur HTTP du simulateur, pour le service de matchmaking (réseau interne uniquement, jamais publié).
/// Actif seulement si le jeu est lancé avec <c>-simulateur</c> (build Linux en <c>-batchmode -nographics</c>).
/// Les requêtes sont traitées une par une, sur le thread principal (la scène n'en supporte qu'une à la fois) :
///   GET  /version → <see cref="InfoSimulateur"/>
///   POST /village → <see cref="ResultatVillage"/>  (scène rechargée)
///   POST /armee   → <see cref="ResultatArmee"/>
///   POST /manche  → <see cref="ResultatManche"/>   (scène rechargée, deux attaques simulées)
/// Port : 8082, ou <c>-port N</c>.
/// </summary>
public class SimulationServer : MonoBehaviour
{
    public const string Flag = "-simulateur";
    private const int MaxBodyBytes = 1024 * 1024;
    /// <summary>Images par seconde quand il n'y a rien à faire (sinon le processus tourne à 100 % d'un cœur).</summary>
    private const int IdleFrameRate = 20;

    [SerializeField] private int port = 8082;

    private readonly ConcurrentQueue<HttpListenerContext> pending = new ConcurrentQueue<HttpListenerContext>();
    private HttpListener listener;
    private MatchSimulator simulator;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), Flag) < 0 || FindAnyObjectByType<SimulationServer>() != null) return;
        GameObject go = new GameObject("Simulation Server");
        DontDestroyOnLoad(go);
        go.AddComponent<SimulationServer>();
    }

    private void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-port");
        if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int value)) port = value;

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = IdleFrameRate;
        Application.runInBackground = true;

        listener = new HttpListener();
        listener.Prefixes.Add("http://*:" + port + "/");
        listener.Start();
        Task.Run(Accept);
        StartCoroutine(Serve());
        Debug.Log("Simulateur prêt sur le port " + port + " (version " + Application.version + ").");
    }

    private void OnDestroy()
    {
        if (listener != null && listener.IsListening) listener.Close();
    }

    /// <summary>Thread d'écoute : ne fait que mettre les requêtes en file (Unity ne s'utilise que sur le thread principal).</summary>
    private async Task Accept()
    {
        while (listener.IsListening)
        {
            try { pending.Enqueue(await listener.GetContextAsync()); }
            catch (Exception e) when (e is HttpListenerException || e is ObjectDisposedException || e is InvalidOperationException) { return; }
        }
    }

    private IEnumerator Serve()
    {
        while (true)
        {
            if (!pending.TryDequeue(out HttpListenerContext context))
            {
                yield return null;
                continue;
            }

            Application.targetFrameRate = -1; // aussi vite que possible pendant un calcul
            Stopwatch watch = Stopwatch.StartNew();
            string path = context.Request.Url.AbsolutePath.Trim('/');
            int status = 500;
            string body = null;
            yield return Guard(Process(context, path, (code, json) => { status = code; body = json; }),
                error =>
                {
                    Debug.LogException(error);
                    status = error is ArgumentException ? 400 : 500;
                    body = JsonUtility.ToJson(new ResultatArmee { ok = false, raison = error.Message });
                });
            Time.captureDeltaTime = 0f;
            Reply(context, status, body);
            Application.targetFrameRate = IdleFrameRate;
            Debug.Log("Simulateur : " + context.Request.HttpMethod + " /" + path + " → " + status + " en " + watch.ElapsedMilliseconds + " ms");
        }
    }

    /// <summary>Traite une requête. <paramref name="reply"/> reçoit le code HTTP et le JSON de la réponse.</summary>
    private IEnumerator Process(HttpListenerContext context, string path, Action<int, string> reply)
    {
        string method = context.Request.HttpMethod;
        if (path == "version" && method == "GET")
        {
            if (simulator == null) simulator = MatchSimulator.Find();
            reply(200, JsonUtility.ToJson(new InfoSimulateur { version = Application.version, argentDepart = simulator.Settings.startingMoney }));
            yield break;
        }

        if (method != "POST" || (path != "village" && path != "armee" && path != "manche"))
        {
            reply(404, "{\"ok\":false,\"raison\":\"Route inconnue.\"}");
            yield break;
        }
        if (context.Request.ContentLength64 > MaxBodyBytes) throw new ArgumentException("Requête trop grande.");
        string json;
        using (StreamReader reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            json = reader.ReadToEnd();
        if (json.Length > MaxBodyBytes) throw new ArgumentException("Requête trop grande.");

        switch (path)
        {
            case "armee":
                if (simulator == null) simulator = MatchSimulator.Find();
                reply(200, JsonUtility.ToJson(simulator.Army(Parse<DemandeArmee>(json))));
                break;

            case "village":
                DemandeVillage village = Parse<DemandeVillage>(json);
                yield return MatchSimulator.ReloadScene();
                simulator = MatchSimulator.Find();
                reply(200, JsonUtility.ToJson(simulator.Village(village)));
                break;

            case "manche":
                DemandeManche round = Parse<DemandeManche>(json);
                yield return MatchSimulator.ReloadScene();
                simulator = MatchSimulator.Find();
                ResultatManche result = new ResultatManche();
                IEnumerator steps = simulator.Round(round, result);
                while (steps.MoveNext()) yield return steps.Current;
                reply(200, JsonUtility.ToJson(result));
                break;
        }
    }

    private static T Parse<T>(string json)
    {
        try
        {
            T value = JsonUtility.FromJson<T>(json);
            if (value == null) throw new ArgumentException("Corps de requête vide.");
            return value;
        }
        catch (Exception e) when (!(e is ArgumentException))
        {
            throw new ArgumentException("JSON invalide : " + e.Message);
        }
    }

    /// <summary>
    /// Exécute une coroutine en attrapant ses exceptions (une exception non attrapée arrêterait
    /// <see cref="Serve"/> et plus aucune requête ne serait traitée). Les coroutines imbriquées sont déroulées ici.
    /// </summary>
    private static IEnumerator Guard(IEnumerator work, Action<Exception> onError)
    {
        bool failed = false;
        Action<Exception> fail = e =>
        {
            failed = true;
            onError(e);
        };

        while (true)
        {
            object current;
            try
            {
                if (!work.MoveNext()) yield break;
                current = work.Current;
            }
            catch (Exception e)
            {
                fail(e);
                yield break;
            }

            if (current is IEnumerator nested)
            {
                IEnumerator guarded = Guard(nested, fail);
                while (guarded.MoveNext()) yield return guarded.Current;
                if (failed) yield break; // l'erreur d'une étape arrête tout le traitement
                continue;
            }
            yield return current;
        }
    }

    private static void Reply(HttpListenerContext context, int status, string json)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json ?? "{}");
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.OutputStream.Close();
        }
        catch (Exception e) when (e is HttpListenerException || e is ObjectDisposedException || e is IOException)
        {
            Debug.LogWarning("Simulateur : réponse impossible (" + e.Message + ").");
        }
    }
}
