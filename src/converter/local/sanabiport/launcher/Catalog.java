package local.sanabiport.launcher;

import java.util.ArrayList;
import java.util.List;

/** The game's own list of its packs (catalog.json of the PC version), with the places changed to the converted packs on the phone. */
final class Catalog {
    static final String PC = "{UnityEngine.AddressableAssets.Addressables.RuntimePath}\\\\StandaloneWindows64\\\\", PHONE = "{UnityEngine.Application.persistentDataPath}/packs/";

    /** Relative names of all packs, with forward slashes. */
    final List<String> packs = new ArrayList<>();
    final String text;

    Catalog(String pc) throws WrongFile {
        StringBuilder s = new StringBuilder(pc.length()); int p = 0;
        for (int a; (a = pc.indexOf(PC, p)) >= 0; ) {
            int from = a + PC.length(), end = pc.indexOf('"', from); if (end < 0) throw new WrongFile("catalog.json is damaged");
            String name = pc.substring(from, end).replace("\\\\", "/"); if (name.indexOf('\\') >= 0 || name.contains("..")) throw new WrongFile("unknown name in catalog.json");
            packs.add(name); s.append(pc, p, a).append(PHONE).append(name); p = end;
        }
        s.append(pc, p, pc.length()); text = s.toString();
        if (packs.isEmpty() || text.contains("RuntimePath")) throw new WrongFile("catalog.json is not the supported version");
    }
}
