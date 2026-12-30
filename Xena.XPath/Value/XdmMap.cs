// Licensed under the Apache License, Version 2.0 (see LICENSE and NOTICE): a .NET port of phoxtrot, Copyright 2026 Philip Helger.
using Xena.XPath.Numerics;
using Xena.XPath.Ops;
using Xena.XPath.Xdm;

namespace Xena.XPath.Value;

/// <summary>
/// An immutable XPath 3.1 map. Keys are atomic values compared with the
/// op:same-key rule (see <c>AtomicComparator.GetMapKey</c>); the
/// original key item is kept for <c>map:keys</c>. Iteration order is
/// insertion order, which is the implementation-defined order XPath allows.
/// <para/>
/// A map is a persistent hash trie: <see cref="Put"/> and
/// <see cref="Remove"/> share everything but the path to the changed entry
/// with the map they were called on, so accumulating n entries one
/// <c>map:put</c> at a time does not copy the map n times. Every entry
/// carries a running number that defines the iteration order; the ordered view
/// is built on first use. Use Builder to construct a map from many
/// entries.
/// </summary>
public sealed class XdmMap : IXdmItem
{
    /// <summary>A map entry.</summary>
    public sealed record KeyValuePair(XdmAtomic Key, XdmSequence Value)
    { }

    /// <summary>An entry as stored in the trie. Never changed after it was made.</summary>
    private sealed class Slot
    {
        internal readonly object mapKey;
        internal readonly int hash;
        // Position in the iteration order; a replaced entry keeps it
        internal readonly long order;
        internal readonly KeyValuePair entry;

        internal Slot(object mapKey, int hash, long order, KeyValuePair entry)
        {
            this.mapKey = mapKey;
            this.hash = hash;
            this.order = order;
            this.entry = entry;
        }
    }

    /// <summary>
    /// A trie node, never changed after it was made. With a non-zero bitmap it is
    /// a 32-way branch over five bits of the hash per level, where each kid is a
    /// Slot or a sub Node. A zero bitmap marks a collision list:
    /// Slots that share their path, compared by key. Depth is limited: seven
    /// levels exhaust the 32-bit hash and a collision list ends a path, so the
    /// recursions below are bounded.
    /// </summary>
    private sealed class Node
    {
        internal readonly int bitmap;
        internal readonly object[] kids;

        internal Node(int bitmap, object[] kids)
        {
            this.bitmap = bitmap;
            this.kids = kids;
        }
    }

    /// <summary>
    /// The number of entries from which Builder.build() creates the trie in
    /// one pass. Below it the entries are inserted one by one: the one-pass build
    /// needs two slot arrays and its counters, which cost more than the few path
    /// copies of a small map (one map per record, as JSON objects are).
    /// </summary>
    private const int OnePassBuildMinSize = 16;

    /// <summary>The shared empty map.</summary>
    public static readonly XdmMap Empty = new XdmMap(null, 0, 0, null, null, new KeyValuePair[0]);

    private readonly Node? root;
    private readonly int size;
    private readonly long nextOrder;
    // The type of all keys / of all values, each a single atomic item. Null means
    // only that it is unknown: replacing and removing entries leaves a type that
    // no entry has any more in place, which is sound, but never restores one
    private readonly AtomicType? keyType;
    private readonly AtomicType? valueType;
    // The entries in iteration order, built on first use
    private volatile KeyValuePair[]? ordered;

    private XdmMap(Node? root, int size, long nextOrder, AtomicType? keyType, AtomicType? valueType, KeyValuePair[]? ordered)
    {
        this.root = root;
        this.size = size;
        this.nextOrder = nextOrder;
        this.keyType = keyType;
        this.valueType = valueType;
        this.ordered = ordered;
    }

    /// <summary>
    /// Look up a key in the trie, iteratively: at each branch level the next five
    /// bits of the hash (lowest first) select the kid; a slot found there matches
    /// if hash and key are equal, a collision list is searched by key only.
    /// </summary>
    private static Slot? Find(Node? root, int hash, object mapKey)
    {
        var node = root;
        var shift = 0;
        while (node != null)
        {
            if (node.bitmap == 0)
            {
                foreach (var innerKid in node.kids)
                    if (((Slot)innerKid).mapKey.Equals(mapKey))
                        return (Slot)innerKid;
                return null;
            }
            var bit = 1 << ((hash >>> shift) & 31);
            if ((node.bitmap & bit) == 0)
                return null;
            var kid = node.kids[int.PopCount(node.bitmap & (bit - 1))];
            if (kid is Slot slot)
                return slot.hash == hash && slot.mapKey.Equals(mapKey) ? slot : null;
            node = (Node)kid;
            shift += 5;
        }
        return null;
    }


    private static object[] InsertAt(object[] kids, int index, object kid)
    {
        var ret = new object[kids.Length + 1];
        Array.Copy(kids, 0, ret, 0, index);
        ret[index] = kid;
        Array.Copy(kids, index, ret, index + 1, kids.Length - index);
        return ret;
    }


    private static object[] RemoveAt(object[] kids, int index)
    {
        var ret = new object[kids.Length - 1];
        Array.Copy(kids, 0, ret, 0, index);
        Array.Copy(kids, index + 1, ret, index, ret.Length - index);
        return ret;
    }


    private static object[] ReplaceAt(object[] kids, int index, object kid)
    {
        object[] ret = [.. kids];
        ret[index] = kid;
        return ret;
    }


    private static Node Split(int shift, Slot first, Slot second)
    {
        var firstCount = (first.hash >>> shift) & 31;
        var secondCount = (second.hash >>> shift) & 31;
        if (firstCount == secondCount)
            return new Node(1 << firstCount, new object[] { Split(shift + 5, first, second) });
        return new Node(1 << firstCount | 1 << secondCount, firstCount < secondCount ? new object[] { first, second } : new object[] { second, first });
    }


    private static Node Assoc(Node? node, int shift, Slot @new)
    {
        if (node == null)
            return new Node(1 << ((@new.hash >>> shift) & 31), new object[] { @new });
        var kids = node.kids;
        if (node.bitmap == 0)
        {
            var collisionHash = ((Slot)kids[0]).hash;
            if (collisionHash != @new.hash)
            {
                // Branch on the bits of this level; the collision list moves one level
                // down, where it is split again if the bits are still the same
                return Assoc(new Node(1 << ((collisionHash >>> shift) & 31), new object[] { node }), shift, @new);
            }
            for (var i = 0; i < kids.Length; ++i)
                if (((Slot)kids[i]).mapKey.Equals(@new.mapKey))
                    return new Node(0, ReplaceAt(kids, i, @new));
            return new Node(0, InsertAt(kids, kids.Length, @new));
        }
        var bit = 1 << ((@new.hash >>> shift) & 31);
        var index = int.PopCount(node.bitmap & (bit - 1));
        if ((node.bitmap & bit) == 0)
            return new Node(node.bitmap | bit, InsertAt(kids, index, @new));
        var kid = kids[index];
        Node sub;
        if (kid is Slot old)
        {
            if (old.mapKey.Equals(@new.mapKey))
                return new Node(node.bitmap, ReplaceAt(kids, index, @new));
            sub = old.hash == @new.hash ? new Node(0, new object[] { old, @new })
                                                                                    : Split(shift + 5, old, @new);
        }
        else
            sub = Assoc((Node)kid, shift + 5, @new);
        return new Node(node.bitmap, ReplaceAt(kids, index, sub));
    }


    private static Node? Dissoc(Node node, int shift, int hash, object mapKey)
    {
        var kids = node.kids;
        if (node.bitmap == 0)
        {
            var innerIndex = 0;
            while (!((Slot)kids[innerIndex]).mapKey.Equals(mapKey))
                innerIndex++;
            return kids.Length == 1 ? null : new Node(0, RemoveAt(kids, innerIndex));
        }
        var bit = 1 << ((hash >>> shift) & 31);
        var index = int.PopCount(node.bitmap & (bit - 1));
        if (kids[index] is Node subNode)
        {
            var sub = Dissoc(subNode, shift + 5, hash, mapKey);
            if (sub != null)
                return new Node(node.bitmap, ReplaceAt(kids, index, sub));
        }
        return kids.Length == 1 ? null : new Node(node.bitmap & ~bit, RemoveAt(kids, index));
    }

    private static bool IsSameHash(Slot[] slots, int from, int to)
    {
        var hash = slots[from].hash;
        for (var i = from + 1; i < to; ++i)
            if (slots[i].hash != hash)
                return false;
        return true;
    }

    /// <summary>
    /// Build the branch node of a range of slots with distinct keys in one pass,
    /// creating every node once: the slots are grouped by the five hash bits of
    /// this level (a stable counting sort, so a collision list keeps the order
    /// of the range), then each group becomes a kid: a single slot as it is,
    /// slots of one hash a collision list, any other group a branch one level
    /// down. This gives the trie that inserting the slots one by one with
    /// Slot) gives. The recursion depth is bounded by
    /// the trie depth, see Node: below the last level (shift 30) all
    /// slots of a group have the same hash.
    /// </summary>
    private static Node BuildRecursive(Slot[] slots, int from, int to, int shift, Slot[] scratch, int[] counts)
    {
        var @base = shift / 5 * 32;
        Array.Fill(counts, 0, @base, 32);
        var bitmap = 0;
        for (var i = from; i < to; ++i)
        {
            var index = (slots[i].hash >>> shift) & 31;
            counts[@base + index]++;
            bitmap |= 1 << index;
        }
        // Counts to start positions, then distribute; afterwards every counter
        // holds the end of its group
        var pos = from;
        for (var index = 0; index < 32; ++index)
        {
            var count = counts[@base + index];
            counts[@base + index] = pos;
            pos += count;
        }
        for (var i = from; i < to; ++i)
        {
            var slot = slots[i];
            scratch[counts[@base + ((slot.hash >>> shift) & 31)]++] = slot;
        }
        Array.Copy(scratch, from, slots, from, to - from);
        var kids = new object[int.PopCount(bitmap)];
        var kid = 0;
        var start = from;
        for (var index = 0; index < 32; ++index)
        {
            if ((bitmap & (1 << index)) == 0)
                continue;
            var end = counts[@base + index];
            if (end - start == 1)
                kids[kid] = slots[start];
            else
                if (IsSameHash(slots, start, end))
                    kids[kid] = new Node(0, slots[start..end]);
                else
                    kids[kid] = BuildRecursive(slots, start, end, shift + 5, scratch, counts);
            kid++;
            start = end;
        }
        return new Node(bitmap, kids);
    }

    /// <summary>
    /// Write all slots below a node into the target array, in trie order (not in
    /// iteration order). The recursion depth is bounded by the trie depth, see
    /// Node.
    /// </summary>
    private static int Collect(Node node, Slot[] target, int start)
    {
        var ret = start;
        foreach (var kid in node.kids)
            if (kid is Slot slot)
                target[ret++] = slot;
            else
                ret = Collect((Node)kid, target, ret);
        return ret;
    }

    private KeyValuePair[] GetOrdered()
    {
        var ret = this.ordered;
        if (ret == null)
        {
            // Racing threads compute the same content
            var slots = new Slot[this.size];
            Collect(this.root!, slots, 0);
            Array.Sort(slots, (x, y) => x.order.CompareTo(y.order));
            ret = new KeyValuePair[this.size];
            for (var i = 0; i < this.size; ++i)
                ret[i] = slots[i].entry;
            this.ordered = ret;
        }
        return ret;
    }

    /// <summary>Create a map with a single entry.</summary>
    public static XdmMap Of(XdmAtomic key, XdmSequence value)
    {
        return new Builder(1).Put(key, value).Build();
    }

    /// <summary>Get the number of entries.</summary>
    public int Count => this.size;

    /// <summary>Check if this map has no entries.</summary>
    public bool IsEmpty => this.size == 0;

    /// <summary>Get the atomic type shared by all keys.</summary>
    public AtomicType? UniformKeyType => this.keyType;

    /// <summary>Get the atomic type shared by all values.</summary>
    public AtomicType? UniformValueType => this.valueType;

    /// <summary>Check if the map contains a key.</summary>
    public bool ContainsKey(XdmAtomic key)
    {
        return GetEntry(key) != null;
    }

    /// <summary>Get the value of a key.</summary>
    public XdmSequence? Get(XdmAtomic key)
    {
        var entry = GetEntry(key);
        return entry == null ? null : entry.Value;
    }

    /// <summary>Get the entry of a key.</summary>
    public KeyValuePair? GetEntry(XdmAtomic key)
    {
        var mapKey = AtomicComparator.GetMapKey(key);
        var slot = Find(this.root, mapKey.GetHashCode(), mapKey);
        return slot == null ? null : slot.entry;
    }

    /// <summary>Add or replace an entry.</summary>
    public XdmMap Put(XdmAtomic key, XdmSequence value)
    {
        var mapKey = AtomicComparator.GetMapKey(key);
        var hash = mapKey.GetHashCode();
        var old = Find(this.root, hash, mapKey);
        var order = old == null ? nextOrder : old.order;
        var root = Assoc(this.root, 0, new Slot(mapKey, hash, order, new KeyValuePair(key, value)));
        var keyType = key.Type;
        var valueType = value.SingleAtomicType;
        var first = this.size == 0;
        return new XdmMap(root, old == null ? size + 1 : this.size, old == null ? nextOrder + 1 : this.nextOrder, first || keyType == this.keyType ? keyType : null, first || valueType == this.valueType ? valueType : null, null);
    }

    /// <summary>Remove a key.</summary>
    public XdmMap Remove(XdmAtomic key)
    {
        var mapKey = AtomicComparator.GetMapKey(key);
        var hash = mapKey.GetHashCode();
        if (Find(this.root, hash, mapKey) == null)
            return this;
        if (this.size == 1)
            return Empty;
        return new XdmMap(Dissoc(this.root!, 0, hash, mapKey), this.size - 1, this.nextOrder, this.keyType, this.valueType, null);
    }

    /// <summary>Remove several keys.</summary>
    public XdmMap RemoveAll(IEnumerable<IXdmItem> keys)
    {
        var ret = this;
        foreach (var key in keys)
            ret = ret.Remove((XdmAtomic)key);
        return ret;
    }

    /// <summary>Get a copy of all entries.</summary>
    public List<KeyValuePair> AllEntries => new(GetOrdered());

    /// <summary>Get the entries as a view.</summary>
    public ICollection<KeyValuePair> Entries()
    {
        return [.. GetOrdered()];
    }

    /// <summary>Get a copy of all keys.</summary>
    public List<XdmAtomic> AllKeys
    {
        get
        {
            var entries = GetOrdered();
            List<XdmAtomic> ret = new(entries.Length);
            foreach (var entry in entries)
                ret.Add(entry.Key);
            return ret;
        }
    }

    public override string ToString()
    {
        return "map(" + this.size + ")";
    }

    /// <summary>
    /// Collects the entries of a map without building a new map per entry. A
    /// builder must not be used after.build().
    /// </summary>
    public sealed class Builder
    {
        private OrderedDictionary<object, KeyValuePair>? map;

        /// <summary>Create an empty builder.</summary>
        public Builder()
        {
            this.map = new();
        }

        /// <summary>Create an empty builder for the expected number of entries.</summary>
        public Builder(int expectedSize)
        {
            this.map = new(expectedSize);
        }

        /// <summary>Create a builder that starts with the entries of a map.</summary>
        public Builder(XdmMap @base)
        {
            ArgumentNullException.ThrowIfNull(@base);
            this.map = new(@base.Count);
            foreach (var entry in @base.GetOrdered())
                this.map[AtomicComparator.GetMapKey(entry.Key)] = entry;
        }

        /// <summary>Get the number of entries added so far.</summary>
        public int Count => this.map!.Count;

        /// <summary>Check if the builder contains a key.</summary>
        public bool ContainsKey(XdmAtomic key)
        {
            return this.map!.ContainsKey(AtomicComparator.GetMapKey(key));
        }

        /// <summary>Get the value of a key added so far.</summary>
        public XdmSequence? Get(XdmAtomic key)
        {
            var entry = this.map!.GetValueOrDefault(AtomicComparator.GetMapKey(key));
            return entry == null ? null : entry.Value;
        }

        /// <summary>
        /// Add an entry or replace an existing one (key and value). The position
        /// of a replaced entry is kept.
        /// </summary>
        public Builder Put(XdmAtomic key, XdmSequence value)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(value);
            this.map![AtomicComparator.GetMapKey(key)] = new KeyValuePair(key, value);
            return this;
        }

        /// <summary>Add an entry only if the key is absent.</summary>
        public bool PutIfAbsent(XdmAtomic key, XdmSequence value)
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(value);
            return this.map!.TryAdd(AtomicComparator.GetMapKey(key), new KeyValuePair(key, value));
        }

        /// <summary>Remove the entry with the key (by the op:same-key rule), if there is one.</summary>
        public Builder Remove(XdmAtomic key)
        {
            this.map!.Remove(AtomicComparator.GetMapKey(key));
            return this;
        }

        /// <summary>
        /// Build the trie from the collected entries in their insertion order (a
        /// replaced entry keeps its first position), numbering them from 0 and
        /// computing the uniform key and value types on the way. From
        /// XdmMap.ONE_PASS_BUILD_MIN_SIZE entries on the trie is built in one
        /// pass (XdmMap._buildRecursive), not by inserting the entries one by
        /// one, which would copy the path of every entry. The
        /// ordered view is set right away. The builder is unusable afterwards (its entry map is
        /// dropped, so a further call fails with a
        /// <c>NullPointerException</c>).
        /// </summary>
        public XdmMap Build()
        {
            var map = this.map;
            this.map = null;
            if (map!.Count == 0)
                return Empty;
            var size = map.Count;
            var ordered = new KeyValuePair[size];
            // Small maps insert their slots one by one (see ONE_PASS_BUILD_MIN_SIZE)
            var onePass = size >= OnePassBuildMinSize;
            var slots = onePass ? new Slot[size] : null;
            Node? root = null;
            AtomicType? keyType = null;
            AtomicType? valueType = null;
            var order = 0;
            foreach (var item in map)
            {
                var entry = item.Value;
                var entryKeyType = entry.Key.Type;
                var entryValueType = entry.Value.SingleAtomicType;
                keyType = order == 0 || entryKeyType == keyType ? entryKeyType : null;
                valueType = order == 0 || entryValueType == valueType ? entryValueType : null;
                var slot = new Slot(item.Key, item.Key.GetHashCode(), order, entry);
                if (onePass)
                    slots![order] = slot;
                else
                    root = Assoc(root, 0, slot);
                ordered[order++] = entry;
            }
            if (onePass)
                root = BuildRecursive(slots!, 0, size, 0, new Slot[size], new int[7 * 32]);
            return new XdmMap(root, order, order, keyType, valueType, ordered);
        }
    }
}
