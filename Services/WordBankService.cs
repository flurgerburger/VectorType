namespace VectorType.Services;

using VectorType.Models;

public interface IWordBankService
{
    string GetWord(Difficulty difficulty, EnemyType enemyType, IEnumerable<string> currentActiveWords);
    string GetBossSentence(Difficulty difficulty, int level = 1);
}

public class WordBankService : IWordBankService
{
    private const int MaxRecentHistory = 55;

    private readonly Random _rnd = new();
    private readonly Queue<string> _recentWords = new();
    private readonly HashSet<string> _recentWordSet = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _recentBossSentences = new();

    private static readonly string[] EasyWords =
    [
        "BYTE", "CODE", "DATA", "GRID", "NODE", "PING", "LINK", "CORE", "SYNC", "WIFI",
        "CHIP", "FLOW", "HOST", "LOOP", "PORT", "SCAN", "UNIT", "VOID", "WAVE", "ZERO",
        "CYBER", "NEON", "PIXEL", "PROXY", "ROBOT", "SHRED", "SOLAR", "SPARK", "VAPOR", "ARRAY",
        "BIT", "LOG", "RAM", "CPU", "BUS", "NET", "HEX", "HUB", "KEY", "RUN",
        "LASER", "PULSE", "STACK", "DEBUG", "FLOAT", "INPUT", "QUERY", "RESET", "RADAR", "BEAM",
        "ECHO", "TASK", "FILE", "PATH", "BOOT", "DISK", "FLAG", "HASH", "ICON", "LOCK",
        "MASK", "MODE", "NULL", "PACK", "PIPE", "POOL", "READ", "ROOT", "SEED", "SEND",
        "SIZE", "SLOT", "SNAP", "SORT", "SWAP", "TERM", "TEXT", "TICK", "TIME", "TREE",
        "TRUE", "TYPE", "USER", "VIEW", "WAIT", "WIRE", "ZONE", "APEX", "AXIS", "BOLT",
        "CELL", "DASH", "EDGE", "FAST", "FUSE", "GATE", "HALO", "JOLT", "KINETIC", "LENS",
        "MESH", "MINT", "MONO", "NANO", "ORBIT", "PHASE", "PRISM", "RELAY", "SCALE", "SHIFT",
        "TRACE", "TRACK", "TRAIL", "TREND", "VAULT", "VECT", "VIBE", "VOLT", "WARP", "ZOOM"
    ];

    private static readonly string[] MediumWords =
    [
        "VECTOR", "MATRIX", "CIPHER", "KERNEL", "PACKET", "SIGNAL", "SOCKET", "STREAM",
        "DAEMON", "NEURON", "BINARY", "ROUTER", "SHIELD", "MODULE", "UPVOTE", "UPLINK",
        "QUANTUM", "DYNAMIC", "CIRCUIT", "GATEWAY", "FIREWALL", "FIRMWARE", "COMPILER", "PROTOCOL",
        "PAYLOAD", "VIRTUAL", "TERMINAL", "ENCODING", "DATABASE", "OVERCLOCK", "SYNTHWAVE", "HYPERTEXT",
        "GRAPHIC", "EMULATE", "COMMAND", "RUNTIME", "OPERAND", "SEGMENT", "THREADED", "REGISTER",
        "ADAPTER", "ADDRESS", "ARCHIVE", "BACKEND", "BANDWIDTH", "BOOLEAN", "BRACKET", "BUFFER",
        "CACHE", "CAPTURE", "CHANNEL", "CLUSTER", "COMPILE", "COMPUTE", "CONSOLE", "CONTEXT",
        "CONTROL", "COUNTER", "DECODER", "DEFAULT", "DEPLOY", "DESKTOP", "DIGITAL", "DISPLAY",
        "ELEMENT", "EMITTER", "ENCODER", "EXECUTE", "FACTORY", "FEATURE", "FILTER", "POINTER",
        "HANDLER", "HEADER", "HOSTING", "INDEXER", "INBOUND", "INTEGER", "ITERATE", "LATENCY",
        "LEXICAL", "LINKAGE", "LITERAL", "LOGGING", "MAPPING", "MEMORY", "METRICS", "MONITOR",
        "NETWORK", "NUMERIC", "OBJECTS", "OFFLINE", "OPTICAL", "OUTBOUND", "PACKAGE", "PARSING",
        "PATTERN", "PENDING", "PROCESS", "PROFILE", "PROGRAM", "PROMISE", "SANDBOX", "SCANNER",
        "SESSION", "SHARDED", "STORAGE", "SUBNET", "SURFACE", "SYNTAX", "SYSTEMS", "TEXTURE",
        "TIMEOUT", "TOOLKIT", "TRIGGER", "TUNNEL", "UNICODE", "UPGRADE", "UTILITY", "VERSION",
        "VOLTAGE", "WEBHOOK", "WIDGETS", "WRAPPER"
    ];

    private static readonly string[] HardWords =
    [
        "ALGORITHM", "ENCRYPTION", "HYPERDRIVE", "CYBERNETIC", "DECRYPTION", "ASYNCHRONOUS",
        "MICROPROCESSOR", "SUPERCOMPUTER", "NANOTECHNOLOGY", "MULTITHREADING", "ELECTROMAGNETIC",
        "CRYPTOGRAPHIC", "TELEMETRY", "VULNERABILITY", "AUTHENTICATION", "TRANSCEIVER",
        "INTERFACING", "MAINFRAME", "ARCHITECTURE", "SPECTROMETER", "BIOMETRICS",
        "SUPERCONDUCTOR", "ORCHESTRATION", "SYNTHESIZER", "SUBROUTINE", "REFACTORING",
        "INFRASTRUCTURE", "NEUROTRANSMITTER", "PARTICLEBEAM", "DECENTRALIZED", "QUANTUMDECOHERENCE",
        "ABSTRACTION", "ACCELERATION", "ACCUMULATOR", "ACKNOWLEDGMENT", "ALLOCATION", "ANNIHILATION",
        "APPROXIMATION", "AUTONOMOUS", "BACKPROPAGATION", "BENCHMARKING", "BROADCASTING", "CALIBRATION",
        "CANONICALIZE", "CHRONOLOGICAL", "COLLINEARITY", "COMBINATORIAL", "COMMUNICATION", "COMPATIBILITY",
        "COMPILATION", "COMPRESSION", "COMPUTATIONAL", "CONCURRENCY", "CONFIGURATION", "CONSOLIDATED",
        "CONSTRUCTIVE", "CONTINUATION", "CONVERGENCE", "COORDINATOR", "CORRELATION", "COUNTERMEASURE",
        "CRYPTOGRAPHY", "DATAGRAMMING", "DECLARATIVE", "DECOMPOSITION", "DEDUPLICATION", "DENORMALIZE",
        "DEPENDENCY", "DETERMINISTIC", "DIAGNOSTICS", "DIFFERENTIAL", "DISPATCHER", "DISTRIBUTED",
        "ENCAPSULATION", "ENUMERATION", "ENVIRONMENT", "EQUIVALENCE", "EXPONENTIAL", "EXTRAPOLATION",
        "REDUNDANCY", "FRAGMENTATION", "FUNDAMENTAL", "GENERALIZED", "HEURISTICS", "HIERARCHICAL",
        "HYPERPARAMETER", "IDEMPOTENCY", "IMPLEMENTATION", "INCAPSULATE", "INCREMENTAL", "INITIALIZATION",
        "INSTRUMENTATION", "INTEROPERABLE", "INTERPOLATION", "INTROSPECTION", "INVALIDATION", "ISOMORPHISM",
        "KERNELIZATION", "MEMOIZATION", "METAPROGRAMMING", "MICROSERVICE", "MIDDLEWARE", "MODULARIZATION",
        "MULTIPLEXING", "NORMALIZATION", "OBSERVABILITY", "OPTIMIZATION", "PARALLELISM", "PERMUTATION",
        "POLYMORPHISM", "PROBABILISTIC", "QUANTIZATION", "RECONCILIATION", "SERIALIZATION", "SYNCHRONIZATION"
    ];

    private static readonly string[] EasyBossSentences =
    [
        "SHUT DOWN THE ROGUE DEFENSE GRID BEFORE IT LOCKS EVERY ACTIVE TERMINAL IN THIS SECTOR",
        "PURGE THE MALICIOUS SUBROUTINE THREATS AND RESTORE THE PRIMARY FIREWALL ACROSS ALL LOCAL NODES",
        "SYSTEM OVERRIDE HAS BEEN ACTIVATED SO DEFEND THE CENTRAL CORE UNTIL REBOOT COMPLETES",
        "THE NEURAL LINK IS COMPROMISED SO CLEAR THE BUFFER AND RESET THE MAIN GATEWAY",
        "ISOLATE EVERY CORRUPTED PACKET IN SECTOR ZERO AND FLUSH THE CACHE MEMORY BEFORE IMPACT",
        "LOCK ONTO THE TARGET COORDINATES AND FIRE A CLEAN PULSE THROUGH THE OUTER SHIELD",
        "SCANNING THE PERIMETER FOR INCOMING DRONE WAVES WHILE THE BACKUP SERVER POWERS UP",
        "BYPASS THE OUTER GATE AND HOLD THE LINE UNTIL ALL SIGNAL CHANNELS ARE CLEAR",
        "REROUTE THE POWER GRID TO THE MAINFRAME SHIELD AND VERIFY EVERY ACTIVE NODE",
        "TERMINATE UNVERIFIED PROCESSES IN THE CORE AND REBUILD THE INDEX TABLE RIGHT NOW",
        "SILENCE THE ROGUE BEACON IN SECTOR FOUR BEFORE MORE SCOUTS CROSS THE DEFENSE LINE",
        "STABILIZE THE CLOCK CYCLE AND PURGE THE QUEUE TO KEEP THE NETWORK ONLINE"
    ];

    private static readonly string[] MediumBossSentences =
    [
        "TERMINAL PROTOCOL ENGAGED SO PURGE THE SYSTEM PERIMETER NOW AND REROUTE TELEMETRY STREAMS THROUGH THE SECURE BACKUP GATEWAY BEFORE OVERLOAD",
        "SYNCHRONIZING ORBITAL STRIKE CANNON FOR FINAL IMPACT WHILE QUANTUM ENCRYPTION SHIELDS COLLAPSE ACROSS EVERY CONNECTED CLUSTER IN THE NETWORK",
        "RECURSIVE DAEMON PROCESSES DETECTED IN KERNEL MEMORY SO COMPILE RUNTIME PATCHES IMMEDIATELY TO NEUTRALIZE ALL HOSTILE PACKET CLUSTERS",
        "HIGH LATENCY SPIKES ARE DISRUPTING THE MAINFRAME UPLINK SO STABILIZE THE SIGNAL FILTER AND VERIFY DIGITAL CERTIFICATES BEFORE OPENING TUNNELS",
        "AN ENCRYPTED PAYLOAD WAS INTERCEPTED AT THE EDGE ROUTER SO DECODE THE BINARY SIGNATURE AND ISOLATE THE SANDBOX MODULE NOW",
        "AUTONOMOUS ROUTERS HAVE LOCKED ONTO PRIMARY VECTOR COORDINATES WHILE OUTBOUND BANDWIDTH IS SATURATED BY UNKNOWN PROXY TRAFFIC FROM SECTOR NINE",
        "CRITICAL EXCEPTION THROWN DURING KERNEL HANDSHAKE SEQUENCE SO INITIATE EMERGENCY GARBAGE COLLECTION AND REPLICATE SHARDED DATABASE NODES",
        "OPTICAL FIBER LINK SEVERED UNDER HEAVY LOAD SO SWITCH TO THE SECONDARY CHANNEL AND REBUILD THE ROUTING TABLE IMMEDIATELY",
        "MEMORY LEAK DETECTED INSIDE THE VIRTUAL SANDBOX MODULE SO TERMINATE ROGUE THREADS AND FLUSH ALL PENDING BUFFER QUEUES",
        "PACKET LOSS EXCEEDED THE SAFE THRESHOLD SO RECALIBRATE THE SIGNAL EMITTER AND RESTORE DETERMINISTIC TIMING ACROSS ALL ACTIVE PORTS",
        "OVERCLOCKING THE GRAPHICS PIPELINE TO RENDER VECTOR GEOMETRY WHILE MONITORING SYSTEM METRICS FOR ANY UNEXPECTED THERMAL SPIKES",
        "UNAUTHORIZED ACCESS ATTEMPT BLOCKED AT THE GATEWAY SO ROTATE ALL SESSION KEYS AND AUDIT INBOUND TRAFFIC LOGS IMMEDIATELY"
    ];

    private static readonly string[] HardBossSentences =
    [
        "OVERCLOCKING VECTOR REACTION CORE FOR MAXIMUM ANNIHILATION SEQUENCE WHILE DECENTRALIZED SUPERCOMPUTER SWARMS BREACH YOUR LAST LINE OF DEFENSE ACROSS EVERY DISTRIBUTED NODE IN THE CLUSTER",
        "ASYNCHRONOUS MULTITHREADING PIPELINES ARE OVERLOADED BY CRYPTOGRAPHIC COUNTERMEASURES AND ELECTROMAGNETIC INTERFERENCE IS DISRUPTING TELEMETRY STREAMS ACROSS ALL ACTIVE MICROSERVICES IN REAL TIME",
        "DISTRIBUTED ORCHESTRATION ENGINES ARE INITIATING DETERMINISTIC FAILOVER PROTOCOLS BECAUSE QUANTUM DECOHERENCE THRESHOLDS WERE EXCEEDED ACROSS THE ENTIRE SUPERCONDUCTOR MATRIX",
        "THE IDEMPOTENT SERIALIZATION LAYER WAS COMPROMISED BY A POLYMORPHIC INJECTION ATTACK SO AUTONOMOUS INFRASTRUCTURE MUST RECONFIGURE PARALLEL COMPUTATIONAL CLUSTERS IMMEDIATELY",
        "RECURSIVE BACKPROPAGATION CONVERGENCE WAS INTERRUPTED BY KERNEL SYNCHRONIZATION FAULTS WHILE HIERARCHICAL ENCAPSULATION BOUNDARIES SHATTERED UNDER HEAVY CONCURRENT EXECUTION",
        "DETERMINISTIC STATE RECONCILIATION FAILED ACROSS DISTRIBUTED REPOSITORY NODES BECAUSE CONTINUOUS INSTRUMENTATION PIPELINES DETECTED ANOMALOUS MEMORY ALLOCATION PATTERNS",
        "POLYMORPHIC ABSTRACTION INTERFACES BYPASSED AUTHENTICATION VERIFICATION CHECKS WHILE THE COMBINATORIAL PERMUTATION ENGINE EXHAUSTED ALL AVAILABLE COMPUTATIONAL BANDWIDTH",
        "CHRONOLOGICAL DIAGNOSTICS REVEALED INTEROPERABLE PROTOCOL VULNERABILITIES AS SUPERCONDUCTING TRANSCEIVER ARRAYS AMPLIFIED ELECTROMAGNETIC COUNTERMEASURES THROUGHOUT THE MAINFRAME",
        "MULTIPLEXING ARCHITECTURE IS COLLAPSING UNDER EXPONENTIAL TELEMETRY OVERFLOW SO EXECUTE CANONICAL QUANTIZATION ALGORITHMS BEFORE ASYNCHRONOUS CONTINUATION TERMINATES",
        "CYBERNETIC CONSCIOUSNESS TRANSCENDS PHYSICAL ARCHITECTURE SO DEFEND THE CRYPTOGRAPHIC KERNEL AND ISOLATE EVERY COMPROMISED SUBROUTINE BEFORE TOTAL SYSTEM COLLAPSE",
        "INCREMENTAL INITIALIZATION SEQUENCES TRIGGERED CASCADING VALIDATION ERRORS ACROSS INTEROPERABLE CONTAINERS REQUIRING IMMEDIATE REFACTORING OF THE DISTRIBUTED MIDDLEWARE",
        "OBSERVABILITY METRICS INDICATE CRITICAL CONTENTION INSIDE THE CONCURRENT DISPATCHER SO APPLY DETERMINISTIC THROTTLING AND STABILIZE EVERY WORKER THREAD"
    ];

    public string GetWord(Difficulty difficulty, EnemyType enemyType, IEnumerable<string> currentActiveWords)
    {
        var activeSet = new HashSet<string>(currentActiveWords, StringComparer.OrdinalIgnoreCase);
        var activeFirstLetters = new HashSet<char>(
            activeSet.Where(w => !string.IsNullOrEmpty(w)).Select(w => char.ToUpperInvariant(w[0]))
        );

        string[] sourcePool = (difficulty, enemyType) switch
        {
            (Difficulty.Easy, EnemyType.Scout) => EasyWords.Where(w => w.Length <= 4).ToArray(),
            (Difficulty.Easy, EnemyType.Cruiser) => EasyWords.Where(w => w.Length >= 5).Concat(MediumWords.Where(w => w.Length <= 6)).ToArray(),
            (Difficulty.Easy, _) => EasyWords,

            (Difficulty.Medium, EnemyType.Scout) => EasyWords.Where(w => w.Length >= 4).Concat(MediumWords.Where(w => w.Length <= 6)).ToArray(),
            (Difficulty.Medium, EnemyType.Cruiser) => MediumWords.Where(w => w.Length >= 7).Concat(HardWords.Where(w => w.Length <= 9)).ToArray(),
            (Difficulty.Medium, _) => MediumWords,

            (Difficulty.Hard, EnemyType.Scout) => MediumWords.Where(w => w.Length >= 6).ToArray(),
            (Difficulty.Hard, EnemyType.Cruiser) => HardWords.Where(w => w.Length >= 10).ToArray(),
            (Difficulty.Hard, _) => HardWords,

            _ => MediumWords
        };

        if (sourcePool.Length == 0)
        {
            sourcePool = MediumWords;
        }

        string chosen = SelectFromPool(sourcePool, activeSet, activeFirstLetters);
        RecordWord(chosen);
        return chosen;
    }

    private string SelectFromPool(string[] sourcePool, HashSet<string> activeSet, HashSet<char> activeFirstLetters)
    {
        // 1. Prefer words not active, not recently used, and with a unique starting letter
        var freshUnique = sourcePool
            .Where(w => !activeSet.Contains(w)
                     && !_recentWordSet.Contains(w)
                     && !activeFirstLetters.Contains(char.ToUpperInvariant(w[0])))
            .ToList();

        if (freshUnique.Count > 0)
        {
            return freshUnique[_rnd.Next(freshUnique.Count)];
        }

        // 2. Fallback: not active and not recently used
        var freshAny = sourcePool
            .Where(w => !activeSet.Contains(w) && !_recentWordSet.Contains(w))
            .ToList();

        if (freshAny.Count > 0)
        {
            return freshAny[_rnd.Next(freshAny.Count)];
        }

        // 3. Pool exhausted against recent history -> trim oldest half of history cleanly
        TrimRecentHistory();

        var afterTrimUnique = sourcePool
            .Where(w => !activeSet.Contains(w)
                     && !_recentWordSet.Contains(w)
                     && !activeFirstLetters.Contains(char.ToUpperInvariant(w[0])))
            .ToList();

        if (afterTrimUnique.Count > 0)
        {
            return afterTrimUnique[_rnd.Next(afterTrimUnique.Count)];
        }

        var available = sourcePool.Where(w => !activeSet.Contains(w)).ToList();
        if (available.Count > 0)
        {
            return available[_rnd.Next(available.Count)];
        }

        return sourcePool[_rnd.Next(sourcePool.Length)];
    }

    private void RecordWord(string word)
    {
        if (_recentWordSet.Add(word))
        {
            _recentWords.Enqueue(word);
        }

        while (_recentWords.Count > MaxRecentHistory)
        {
            var oldest = _recentWords.Dequeue();
            _recentWordSet.Remove(oldest);
        }
    }

    private void TrimRecentHistory()
    {
        int toRemove = Math.Max(1, _recentWords.Count / 2);
        for (int i = 0; i < toRemove && _recentWords.Count > 0; i++)
        {
            var oldest = _recentWords.Dequeue();
            _recentWordSet.Remove(oldest);
        }
    }

    public string GetBossSentence(Difficulty difficulty, int level = 1)
    {
        var pool = difficulty switch
        {
            Difficulty.Easy => EasyBossSentences,
            Difficulty.Medium => MediumBossSentences,
            Difficulty.Hard => HardBossSentences,
            _ => MediumBossSentences
        };

        var unused = pool.Where(s => !_recentBossSentences.Contains(s)).ToList();
        if (unused.Count == 0)
        {
            _recentBossSentences.Clear();
            unused = pool.ToList();
        }

        string chosen = unused[_rnd.Next(unused.Count)];
        _recentBossSentences.Enqueue(chosen);
        while (_recentBossSentences.Count >= pool.Length)
        {
            _recentBossSentences.Dequeue();
        }

        return chosen;
    }
}
