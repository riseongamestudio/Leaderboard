package com.riseon.leaderboard;

import android.app.Activity;
import android.os.Bundle;
import java.util.concurrent.ConcurrentHashMap;
import android.content.Intent;
import com.google.android.gms.common.api.ApiException;
import com.google.android.gms.common.api.ResolvableApiException;
import com.google.android.gms.common.data.DataBufferUtils;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.LeaderboardsClient;
import com.google.android.gms.games.AnnotatedData;
import com.google.android.gms.games.Player;
import com.google.android.gms.games.leaderboard.LeaderboardScore;
import com.google.android.gms.games.leaderboard.LeaderboardScoreBuffer;
import com.google.android.gms.tasks.Task;
import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.atomic.AtomicLong;
import org.json.JSONArray;
import org.json.JSONObject;

public final class LeaderboardBridge {
    public interface Callback { void complete(String json); }
    private final Activity activity;
    private final LeaderboardsClient client;
    private final Map<Long, HeldPage> pages = new HashMap<>();
    private static final class HeldPage {
        final LeaderboardsClient.LeaderboardScores data; boolean released;
        HeldPage(LeaderboardsClient.LeaderboardScores data) { this.data = data; }
        void release() { if (!released) { released = true; if (data != null) data.release(); } }
    }
    private long serial;
    private final AtomicLong epoch = new AtomicLong();
    private String friendsBoard;
    private int friendsTime, friendsCount;
    private boolean friendsAround;
    private static boolean showing;
    public LeaderboardBridge(Activity activity) { this.activity = activity; client = PlayGames.getLeaderboardsClient(activity); }
    public void release(long id) { activity.runOnUiThread(() -> { HeldPage value = pages.remove(id); if (value != null) value.release(); }); }
    public void invalidate() {
        epoch.incrementAndGet();
        activity.runOnUiThread(() -> { for (HeldPage page : pages.values()) page.release(); pages.clear(); });
    }
    private static JSONObject status(String code) { try { return new JSONObject().put("code", code); } catch (Exception e) { throw new IllegalStateException(e); } }
    private static void send(Callback callback, JSONObject value) { callback.complete(value.toString()); }
    private static void fail(Callback callback, Exception error) {
        fail(callback, error, false, false);
    }
    private static void fail(Callback callback, Exception error, boolean friendsQuery, boolean consentAction) {
        try {
            String code = friendsQuery && error instanceof ResolvableApiException ? "ConsentRequired" : "Unavailable";
            String nativeCode = error instanceof ApiException ? Integer.toString(((ApiException) error).getStatusCode()) : error.getClass().getSimpleName();
            if ("16".equals(nativeCode)) code = consentAction ? "Denied" : "Canceled";
            if ("4".equals(nativeCode)) code = "NotAuthenticated";
            if ("7".equals(nativeCode)) code = "Unavailable";
            send(callback, status(code).put("domain", error.getClass().getName()).put("vendorCode", nativeCode).put("message", error.getMessage()));
        } catch (Exception e) { send(callback, status("Unavailable")); }
    }
    public void submit(String board, long score, String tag, Callback callback) {
        activity.runOnUiThread(() -> {
            try {
                Task<?> task = tag == null || tag.isEmpty() ? client.submitScoreImmediate(board, score) : client.submitScoreImmediate(board, score, tag);
                task.addOnCompleteListener(result -> {
                    if (result.isCanceled()) send(callback, status("UnknownOutcome"));
                    else if (!result.isSuccessful()) fail(callback, result.getException());
                    else send(callback, status("Success"));
                });
            } catch (Exception e) { fail(callback, e); }
        });
    }
    public void load(String board, int time, int collection, int count, boolean around, long next, Callback callback) {
        activity.runOnUiThread(() -> {
            final long owner = epoch.get();
            final HeldPage previous = next == 0 ? null : pages.remove(next);
            if (next != 0 && previous == null) { send(callback, status("StaleCursor")); return; }
            if (collection == 3) { friendsBoard = board; friendsTime = time; friendsCount = count; friendsAround = around; }
            try {
                Task<AnnotatedData<LeaderboardsClient.LeaderboardScores>> task = previous != null ? client.loadMoreScores(previous.data.getScores(), count, 0)
                    : around ? client.loadPlayerCenteredScores(board, time, collection, count) : client.loadTopScores(board, time, collection, count);
                task.addOnCompleteListener(result -> {
                    if (previous != null) previous.release();
                    if (result.isCanceled()) { send(callback, status("Canceled")); return; }
                    if (!result.isSuccessful()) { fail(callback, result.getException(), collection == 3, false); return; }
                    final HeldPage held = new HeldPage(result.getResult().get());
                    final LeaderboardsClient.LeaderboardScores data = held.data;
                    if (owner != epoch.get()) { held.release(); send(callback, status("StaleCursor")); return; }
                    try {
                        LeaderboardScoreBuffer scores = data.getScores(); JSONArray rows = new JSONArray();
                        for (int i = 0; i < scores.getCount(); i++) rows.put(row(scores.get(i)));
                        JSONObject reply = status("Success").put("rows", rows).put("stale", result.getResult().isStale());
                        if (DataBufferUtils.hasNextPage(scores)) { long id = ++serial; pages.put(id, held); reply.put("next", id); }
                        if (owner != epoch.get()) { pages.values().remove(held); held.release(); send(callback, status("StaleCursor")); return; }
                        client.loadCurrentPlayerLeaderboardScore(board, time, collection).addOnCompleteListener(own -> {
                            if (!pages.containsValue(held)) held.release();
                            if (owner != epoch.get()) { send(callback, status("StaleCursor")); return; }
                            if (own.isCanceled()) { pages.values().remove(held); held.release(); send(callback, status("Canceled")); return; }
                            if (!own.isSuccessful()) { pages.values().remove(held); held.release(); fail(callback, own.getException(), collection == 3, false); return; }
                            try { reply.put("stale", reply.getBoolean("stale") || own.getResult().isStale()); if (own.getResult().get() != null) reply.put("own", row(own.getResult().get())); send(callback, reply); }
                            catch (Exception e) { fail(callback, e); }
                        });
                    } catch (Exception e) { pages.values().remove(held); held.release(); fail(callback, e); }
                });
            } catch (Exception e) { if (previous != null) previous.release(); fail(callback, e); }
        });
    }
    private static JSONObject row(LeaderboardScore score) throws Exception {
        JSONObject row = new JSONObject().put("rank", score.getRank()).put("score", score.getRawScore()).put("tag", score.getScoreTag());
        Player player = score.getScoreHolder();
        if (player != null) { row.put("id", player.getPlayerId()).put("name", player.getDisplayName()); if (player.getIconImageUri() != null) row.put("photo", player.getIconImageUri().toString()); }
        return row;
    }
    public void requestFriends(Callback callback) {
        activity.runOnUiThread(() -> {
            if (friendsBoard == null) { send(callback, status("ConsentRequired")); return; }
            if (showing) { send(callback, status("Busy")); return; }
            showing = true;
            try {
                Task<AnnotatedData<LeaderboardsClient.LeaderboardScores>> query = friendsAround ? client.loadPlayerCenteredScores(friendsBoard, friendsTime, 3, friendsCount, true) : client.loadTopScores(friendsBoard, friendsTime, 3, friendsCount, true);
                query.addOnCompleteListener(result -> {
                    if (result.isCanceled()) { showing = false; send(callback, status("Denied")); }
                    else if (result.isSuccessful()) { if (result.getResult().get() != null) result.getResult().get().release(); showing = false; send(callback, status("Granted")); }
                    else if (result.getException() instanceof ResolvableApiException) {
                        present(((ResolvableApiException) result.getException()).getResolution().getIntentSender(), null, callback, true);
                    } else { showing = false; fail(callback, result.getException(), true, true); }
                });
            } catch (Exception e) { showing = false; fail(callback, e); }
        });
    }
    public void show(String board, int time, int collection, Callback callback) {
        activity.runOnUiThread(() -> {
            if (showing) { send(callback, status("Busy")); return; }
            showing = true;
            try {
                client.getLeaderboardIntent(board, time, collection).addOnCompleteListener(result -> {
                    if (result.isCanceled()) { showing = false; send(callback, status("Canceled")); }
                    else if (!result.isSuccessful()) { showing = false; fail(callback, result.getException()); }
                    else present(null, result.getResult(), callback, false);
                });
            } catch (Exception e) { showing = false; fail(callback, e); }
        });
    }
    private static final Map<Long, NativeRequest> ui = new ConcurrentHashMap<>();
    private static long uiSerial;
    private static final class NativeRequest {
        android.content.IntentSender sender; Intent intent; Callback callback; boolean consent;
    }
    private void present(android.content.IntentSender sender, Intent intent, Callback callback, boolean consent) {
        NativeRequest request = new NativeRequest(); request.sender = sender; request.intent = intent; request.callback = callback; request.consent = consent;
        long id = ++uiSerial; ui.put(id, request);
        try { activity.startActivity(new Intent(activity, NativeUI.class).putExtra("request", id)); }
        catch (Exception error) { ui.remove(id); showing = false; fail(callback, error); }
    }
    public static final class NativeUI extends Activity {
        private NativeRequest request; private long id;
        @Override public void onCreate(Bundle saved) {
            super.onCreate(saved); id = getIntent().getLongExtra("request", 0); request = ui.get(id);
            if (request == null) { showing = false; finish(); return; }
            if (saved != null) return;
            try { if (request.sender != null) startIntentSenderForResult(request.sender, 1204, null, 0, 0, 0); else startActivityForResult(request.intent, 1204); }
            catch (Exception error) { NativeRequest done = request; request = null; ui.remove(id); showing = false; finish(); fail(done.callback, error); }
        }
        @Override public void onActivityResult(int code, int result, Intent data) {
            super.onActivityResult(code, result, data); if (code != 1204 || request == null) return;
            NativeRequest done = request; request = null; ui.remove(id); showing = false; finish();
            send(done.callback, status(done.consent ? result == Activity.RESULT_OK ? "Granted" : "Denied" : "Closed"));
        }
        @Override public void onDestroy() {
            super.onDestroy(); if (!isChangingConfigurations() && request != null) { NativeRequest done = request; request = null; ui.remove(id); showing = false; send(done.callback, status("Unavailable")); }
        }
    }
}
