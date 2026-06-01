(() => {
  const root = document.getElementById("guest-app");
  if (!root) return;
  const byId = id => document.getElementById(id);
  const connection = new signalR.HubConnectionBuilder().withUrl("/hubs/game").withAutomaticReconnect().build();
  let pin = root.dataset.pin.trim();
  let nickname = root.dataset.nickname.trim();
  let joined = false;
  let startPromise = null;
  let joinPromise = null;
  let submittedQuestionId = null;
  let eligibleFromQuestionNumber = 1;
  let timerHandle;
  const ordinal = rank => rank === 1 ? "st" : rank === 2 ? "nd" : rank === 3 ? "rd" : "th";
  const formatTime = milliseconds => `${(milliseconds / 1000).toFixed(2)} sec`;
  const optionLabels = ["A", "B", "C", "D"];

  function renderOptionContent(target, option, index) {
    const marker = document.createElement("span");
    marker.className = "answer-marker";
    marker.textContent = optionLabels[index];
    const copy = document.createElement("span");
    copy.className = "answer-copy";
    copy.textContent = option.isCorrect === null ? option.text : `${option.text} - ${option.answerCount} answer(s)`;
    target.append(marker, copy);
    if (option.isCorrect !== null) {
      const result = document.createElement("span");
      result.className = "answer-result";
      result.textContent = option.isCorrect ? "Correct" : "Incorrect";
      target.append(result);
    }
  }

  const tokenKey = () => `quizbee.reconnect.${pin}`;
  const showError = error => {
    const node = byId("guest-error");
    node.textContent = error?.message || String(error);
    node.classList.remove("d-none");
    setConnectionState("error", "Needs attention");
  };
  const clearError = () => byId("guest-error").classList.add("d-none");
  const setConnectionState = (state, label) => {
    root.dataset.connectionState = state;
    byId("guest-status").textContent = label;
  };

  async function ensureConnected() {
    if (connection.state === signalR.HubConnectionState.Connected) return;
    if (connection.state === signalR.HubConnectionState.Disconnected) {
      startPromise ??= connection.start().finally(() => startPromise = null);
    }
    if (startPromise) {
      await startPromise;
      return;
    }
    throw new Error("The quiz connection is reconnecting. Try again in a moment.");
  }

  async function joinCore() {
    clearError();
    const button = byId("guest-join-button");
    button.disabled = true;
    button.textContent = "Joining...";
    await ensureConnected();
    try {
      await connection.invoke("JoinGame", pin, nickname, localStorage.getItem(tokenKey()));
    } finally {
      button.disabled = false;
      button.textContent = "Join quiz";
    }
  }

  function join() {
    joinPromise ??= joinCore().finally(() => joinPromise = null);
    return joinPromise;
  }

  function startTimer(snapshot) {
    clearInterval(timerHandle);
    const target = byId("guest-timer");
    if (snapshot.state !== "QuestionOpen" || !snapshot.questionStartedAtUtc) {
      target.textContent = "";
      return;
    }
    const update = () => {
      const elapsed = (Date.now() - new Date(snapshot.questionStartedAtUtc).getTime()) / 1000;
      target.textContent = `${Math.max(0, Math.ceil(snapshot.question.timerSeconds - elapsed))} sec`;
    };
    update();
    timerHandle = setInterval(update, 250);
  }

  function renderLeaderboard(entries, title) {
    const target = byId("guest-leaderboard");
    target.replaceChildren();
    if (!entries?.length) return;
    const heading = document.createElement("h2");
    heading.textContent = title;
    target.append(heading);
    entries.forEach(entry => {
      const row = document.createElement("div");
      row.className = "leaderboard-row";
      [entry.rank, entry.nickname, entry.displayMetric].forEach(value => {
        const span = document.createElement("span");
        span.textContent = value;
        row.append(span);
      });
      target.append(row);
    });
  }

  function renderQuestionWinner(result, animation = "None") {
    const target = byId("guest-question-winner");
    target.replaceChildren();
    if (!result) return;
    const heading = document.createElement("h2");
    heading.textContent = "Fastest correct";
    target.append(heading);
    if (!result.placements.length) {
      const empty = document.createElement("p");
      empty.textContent = "No correct answer for this question.";
      target.append(empty);
      return;
    }
    result.placements.forEach(entry => {
      const row = document.createElement("div");
      row.className = `winner-row winner-place-${entry.placement} winner-animation-${animation.toLowerCase()}`;
      [entry.placement + ordinal(entry.placement), entry.nickname, formatTime(entry.responseMilliseconds)].forEach(value => {
        const span = document.createElement("span");
        span.textContent = value;
        row.append(span);
      });
      target.append(row);
    });
  }

  function render(snapshot) {
    const options = byId("guest-options");
    const feedback = byId("guest-feedback");
    const image = byId("guest-question-image");
    options.replaceChildren();
    feedback.textContent = "";
    byId("guest-question-winner").replaceChildren();
    byId("guest-leaderboard").replaceChildren();
    byId("guest-brand-title").textContent = snapshot.quizTitle;
    image.classList.add("d-none");
    setConnectionState("connected", snapshot.state);
    byId("guest-progress").textContent = snapshot.currentQuestionNumber > 0
      ? `Question ${snapshot.currentQuestionNumber} of ${snapshot.totalQuestions}` : `${snapshot.playerCount} player(s) joined`;
    byId("guest-top-progress").textContent = snapshot.currentQuestionNumber > 0
      ? `${snapshot.currentQuestionNumber} / ${snapshot.totalQuestions}` : "";

    if (!snapshot.question) {
      byId("guest-question-text").textContent = snapshot.state === "Completed" ? "Quiz complete" : "Waiting for the host to start...";
      if (snapshot.state === "Completed") renderLeaderboard(snapshot.leaderboard, "Final podium");
      startTimer(snapshot);
      return;
    }
    byId("guest-question-text").textContent = snapshot.question.text;
    if (snapshot.question.imagePath) {
      image.src = snapshot.question.imagePath;
      image.classList.remove("d-none");
    }
    if (snapshot.state === "QuestionOpen" && submittedQuestionId !== snapshot.question.id) submittedQuestionId = null;
    options.dataset.optionCount = snapshot.question.options.length;
    snapshot.question.options.forEach((option, index) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = `answer-option option-${index + 1} ${option.isCorrect === true ? "correct" : option.isCorrect === false ? "wrong" : ""}`;
      button.setAttribute("aria-label", `Answer ${optionLabels[index]}: ${option.text}`);
      renderOptionContent(button, option, index);
      button.disabled = snapshot.state !== "QuestionOpen" || submittedQuestionId === snapshot.question.id
        || snapshot.currentQuestionNumber < eligibleFromQuestionNumber;
      button.addEventListener("click", async () => {
        try {
          submittedQuestionId = snapshot.question.id;
          button.classList.add("selected");
          button.setAttribute("aria-pressed", "true");
          options.querySelectorAll("button").forEach(x => x.disabled = true);
          feedback.textContent = "Answer locked in. Waiting for the round result...";
          await connection.invoke("SubmitAnswer", pin, option.id);
        } catch (error) {
          submittedQuestionId = null;
          showError(error);
        }
      });
      options.append(button);
    });
    if (snapshot.state === "Leaderboard") renderLeaderboard(snapshot.leaderboard, "Leaderboard");
    if (snapshot.state === "Completed") renderLeaderboard(snapshot.leaderboard, "Final podium");
    renderQuestionWinner(snapshot.questionWinner, snapshot.winnerRevealAnimation);
    startTimer(snapshot);
  }

  connection.on("Joined", result => {
    joined = true;
    setConnectionState("connected", "Connected");
    eligibleFromQuestionNumber = result.eligibleFromQuestionNumber;
    localStorage.setItem(tokenKey(), result.reconnectToken);
    byId("guest-join").classList.add("d-none");
    byId("guest-stage").classList.remove("d-none");
    clearError();
    render(result.snapshot);
    if (result.snapshot.currentQuestionNumber > 0 && result.snapshot.currentQuestionNumber < eligibleFromQuestionNumber) {
      byId("guest-feedback").textContent = `You joined during a question. Scoring starts with question ${eligibleFromQuestionNumber}.`;
    }
  });
  connection.on("StateChanged", render);
  connection.on("AnswerAccepted", receipt => {
    byId("guest-feedback").textContent = receipt.isCorrect
      ? `Correct! +${receipt.pointsAwarded} points. Total: ${receipt.totalScore}`
      : `Answer received. Total: ${receipt.totalScore}`;
  });
  connection.onreconnecting(() => setConnectionState("reconnecting", "Reconnecting..."));
  connection.onreconnected(() => join().catch(showError));
  connection.onclose(() => {
    if (joined) setConnectionState("error", "Disconnected. Refresh to reconnect.");
  });

  byId("guest-join-form").addEventListener("submit", event => {
    event.preventDefault();
    pin = byId("guest-pin").value.trim();
    nickname = byId("guest-nickname").value.trim();
    join().catch(showError);
  });
  if (pin && nickname) join().catch(showError);
})();
