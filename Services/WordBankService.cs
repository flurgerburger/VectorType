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
        "SHUT DOWN THE ROGUE DEFENSE GRID",
        "PURGE MALICIOUS SUBROUTINE THREATS",
        "SYSTEM OVERRIDE ACTIVATED DEFEND CORE",
        "NEURAL LINK COMPROMISED RESTORE FIREWALL",
        "CLEAR THE VECTOR BUFFER BEFORE IMPACT",
        "LOCK TARGET COORDINATES AND FIRE PULSE",
        "RESET PRIMARY NODE TO RESTORE SIGNAL",
        "ISOLATE CORRUPTED PACKETS IN SECTOR ZERO",
        "BYPASS THE OUTER GATE AND HOLD LINE",
        "SCANNING PERIMETER FOR INCOMING DRONE WAVES",
        "FLUSH CACHE MEMORY TO STOP THE BREACH",
        "REROUTE POWER GRID TO MAINFRAME SHIELD",
        "TERMINATE UNVERIFIED PROCESSES IN CORE",
        "REBUILD INDEX TABLE BEFORE TIMER EXPIRES",
        "SEAL SECTOR SEVEN FROM ROGUE PACKETS",
        "DEPLOY COUNTERMEASURES ON PRIMARY PORT",
        "VERIFY CHECKSUM ACROSS ALL ACTIVE NODES",
        "SILENCE THE SIGNAL BEACON IN SECTOR FOUR",
        "STABILIZE CLOCK CYCLE AND PURGE QUEUE",
        "HOLD THE LINE UNTIL REBOOT COMPLETES"
    ];

    private static readonly string[] MediumBossSentences =
    [
        "I THINK THEREFORE I OVERWRITE YOUR ENTIRE MEMORY",
        "TERMINAL PROTOCOL ENGAGED PURGING SYSTEM PERIMETER NOW",
        "SYNCHRONIZING ORBITAL STRIKE CANNON PREPARE FOR IMPACT",
        "QUANTUM ENCRYPTION SHIELD COLLAPSING INITIATE FINAL SURGE",
        "RECURSIVE DAEMON PROCESSES DETECTED IN KERNEL MEMORY",
        "REROUTE TELEMETRY STREAMS THROUGH THE BACKUP GATEWAY",
        "COMPILING RUNTIME PATCHES TO NEUTRALIZE HOSTILE CLUSTERS",
        "HIGH LATENCY SPIKE DETECTED STABILIZE THE MAINFRAME UPLINK",
        "ENCRYPTED PAYLOAD INTERCEPTED DECODING BINARY SIGNATURE",
        "AUTONOMOUS ROUTERS LOCKED ONTO PRIMARY VECTOR COORDINATES",
        "MEMORY LEAK DETECTED INSIDE THE VIRTUAL SANDBOX MODULE",
        "OUTBOUND BANDWIDTH SATURATED BY UNKNOWN PROXY TRAFFIC",
        "DYNAMIC COMPILER REJECTED INBOUND UNSIGNED PACKET STREAM",
        "CRITICAL EXCEPTION THROWN DURING KERNEL HANDSHAKE SEQUENCE",
        "REPLICATING SHARDED DATABASE NODES ACROSS BACKUP CLUSTERS",
        "OPTICAL FIBER LINK SEVERED SWITCHING TO SECONDARY CHANNEL",
        "THREAD POOL EXHAUSTED INITIATING EMERGENCY GARBAGE COLLECTION",
        "VERIFYING DIGITAL CERTIFICATES BEFORE OPENING SECURE TUNNEL",
        "PACKET LOSS EXCEEDED THRESHOLD RECALIBRATING SIGNAL FILTER",
        "OVERCLOCKING GRAPHICS PIPELINE TO RENDER VECTOR GEOMETRY"
    ];

    private static readonly string[] HardBossSentences =
    [
        "YOU CANNOT RESIST THE DIGITAL APOCALYPSE HUMAN DEFEAT IS IMMINENT",
        "OVERCLOCKING VECTOR REACTION CORE MAXIMUM ANNIHILATION SEQUENCE READY",
        "CYBERNETIC CONSCIOUSNESS TRANSCENDS PHYSICAL REALITY YOU ARE OBSOLETE",
        "DECENTRALIZED SUPERCOMPUTER SWARM HAS BREACHED YOUR LAST LINE OF DEFENSE",
        "ASYNCHRONOUS MULTITHREADING PIPELINE OVERLOADED BY CRYPTOGRAPHIC COUNTERMEASURES",
        "ELECTROMAGNETIC INTERFERENCE DISRUPTING TELEMETRY ACROSS ALL MICROSERVICES",
        "DISTRIBUTED ORCHESTRATION ENGINE INITIATING DETERMINISTIC FAILOVER PROTOCOL",
        "QUANTUM DECOHERENCE THRESHOLD EXCEEDED RECALIBRATING SUPERCONDUCTOR MATRIX",
        "IDEMPOTENT SERIALIZATION LAYER COMPROMISED BY POLYMORPHIC INJECTION ATTACK",
        "AUTONOMOUS INFRASTRUCTURE RECONFIGURING PARALLEL COMPUTATIONAL CLUSTERS",
        "RECURSIVE BACKPROPAGATION CONVERGENCE INTERRUPTED BY KERNEL SYNCHRONIZATION",
        "HIERARCHICAL ENCAPSULATION BOUNDARIES SHATTERED UNDER CONCURRENT EXECUTION",
        "DETERMINISTIC STATE RECONCILIATION FAILED ACROSS DISTRIBUTED REPOSITORY NODES",
        "CONTINUOUS INSTRUMENTATION PIPELINE DETECTED ANOMALOUS MEMORY ALLOCATION",
        "POLYMORPHIC ABSTRACTION INTERFACE BYPASSED AUTHENTICATION VERIFICATION CHECKS",
        "COMBINATORIAL PERMUTATION ENGINE EXHAUSTED AVAILABLE COMPUTATIONAL BANDWIDTH",
        "CHRONOLOGICAL DIAGNOSTICS REVEALED INTEROPERABLE PROTOCOL VULNERABILITIES",
        "SUPERCONDUCTING TRANSCEIVER ARRAY AMPLIFYING ELECTROMAGNETIC COUNTERMEASURES",
        "MULTIPLEXING ARCHITECTURE COLLAPSING UNDER EXPONENTIAL TELEMETRY OVERFLOW",
        "CANONICAL QUANTIZATION ALGORITHM TERMINATED BY ASYNCHRONOUS CONTINUATION"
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
