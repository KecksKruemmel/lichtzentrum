package de.keckskruemmel.keckslicht;

import java.io.IOException;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetAddress;
import java.nio.charset.StandardCharsets;
import java.util.Locale;
import java.util.concurrent.atomic.AtomicBoolean;
import net.fabricmc.api.ClientModInitializer;
import net.minecraft.client.Minecraft;
import net.minecraft.client.player.LocalPlayer;
import net.minecraft.world.effect.MobEffectInstance;
import net.minecraft.world.level.Level;

public final class KecksLicht implements ClientModInitializer {
	private static final int PORT = 12772;
	private static final String MENU = "{\"spiel\":\"minecraft\"}";
	private final AtomicBoolean waiting = new AtomicBoolean();
	private volatile String now = MENU;

	@Override
	public void onInitializeClient() {
		Thread thread = new Thread(this::run, "Kecks Licht");
		thread.setDaemon(true);
		thread.start();
	}

	private void run() {
		String sent = MENU;
		int quiet = 0;
		try (DatagramSocket socket = new DatagramSocket(0, InetAddress.getLoopbackAddress())) {
			while (true) {
				Thread.sleep(100);
				Minecraft mc = Minecraft.getInstance();
				if (mc != null && waiting.compareAndSet(false, true)) mc.execute(() -> {
					try {
						now = read(mc);
					} finally {
						waiting.set(false);
					}
				});
				String text = now;
				quiet++;
				if (text.equals(sent) && (text.equals(MENU) || quiet < 10)) continue;
				quiet = 0;
				sent = text;
				byte[] data = text.getBytes(StandardCharsets.UTF_8);
				try {
					socket.send(new DatagramPacket(data, data.length, InetAddress.getLoopbackAddress(), PORT));
				} catch (IOException ignored) {
				}
			}
		} catch (IOException | InterruptedException ignored) {
		}
	}

	private static String read(Minecraft mc) {
		LocalPlayer p = mc.player;
		if (p == null || mc.level == null) return MENU;
		String world = mc.level.dimension() == Level.NETHER ? "nether" : mc.level.dimension() == Level.END ? "end" : "";
		return String.format(Locale.ROOT, "{\"spiel\":\"minecraft\",\"leben\":%.3f,\"hunger\":%.2f,\"luft\":%.2f,\"licht\":%.2f,\"level\":%d,\"welt\":\"%s\",\"feuer\":%b,\"wasser\":%b,\"lava\":%b,\"frost\":%.2f,\"gift\":%b,\"wither\":%b}",
			p.getHealth() / Math.max(1f, p.getMaxHealth()), p.getFoodData().getFoodLevel() / 20f, Math.max(0, p.getAirSupply()) / (float) Math.max(1, p.getMaxAirSupply()),
			mc.level.getMaxLocalRawBrightness(p.blockPosition()) / 15f, p.experienceLevel, world, p.isOnFire(), p.isUnderWater(),
			p.isInLava(), p.getPercentFrozen(), has(p, "poison"), has(p, "wither"));
	}

	private static boolean has(LocalPlayer p, String effect) {
		for (MobEffectInstance e : p.getActiveEffects()) if (e.getDescriptionId().equals("effect.minecraft." + effect)) return true;
		return false;
	}
}
