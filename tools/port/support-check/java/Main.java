import java.util.LinkedHashMap;
import java.util.Locale;
import java.util.Map;
import java.util.function.Consumer;

public final class Main {
    private static final Map<String, Consumer<CheckOut>> GROUPS = new LinkedHashMap<>();

    static {
        GROUPS.put("group1", Group1Collections::run);
        GROUPS.put("group2", Group2Numbers::run);
        GROUPS.put("group3", Group3BuffersFiles::run);
        GROUPS.put("group4", Group4TextsTime::run);
        GROUPS.put("group5", Group5StreamsOptional::run);
        GROUPS.put("group6", Group6Threads::run);
    }

    public static void main(String[] args) {
        Locale.setDefault(Locale.ROOT);
        String[] requested = (args.length == 0 || (args.length == 1 && args[0].equals("all")))
                ? GROUPS.keySet().toArray(new String[0])
                : args;

        CheckOut out = new CheckOut();
        for (String name : requested) {
            Consumer<CheckOut> run = GROUPS.get(name);
            if (run == null) {
                System.err.println("Unknown group: " + name);
                System.exit(2);
            }
            run.accept(out);
        }
    }
}
